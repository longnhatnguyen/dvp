using System.Net;
using System.Text.Json.Nodes;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// Test bắt buộc #8 (khoá tạm), locked_out có retryAfterSeconds (v1.1), reset-password gỡ khoá tạm (v1.1 mục 6),
/// disabled chỉ báo khi mật khẩu đúng (mục 1). Mỗi test khoá một tài khoản khác nhau.
/// </summary>
public sealed class LockoutTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    private const int LockoutSeconds = 15 * 60;

    private async Task<JsonObject> LockAsync(ApiSession session, string userName)
    {
        for (var attempt = 1; attempt <= 4; attempt++)
        {
            using var wrong = await session.PostLoginAsync(userName, $"sai-mat-khau-{attempt}");
            await Expect.Problem(wrong, HttpStatusCode.Unauthorized, "invalid_credentials");
        }
        // Lần sai thứ 5 là lần làm khoá; contract không nói rõ nó trả mã nào, chỉ cần 401.
        using (var fifth = await session.PostLoginAsync(userName, "sai-mat-khau-5"))
            await Expect.Status(fifth, HttpStatusCode.Unauthorized);

        using var correct = await session.PostLoginAsync(userName, factory.DemoPassword);
        return await Expect.Problem(correct, HttpStatusCode.Unauthorized, "locked_out");
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_account_even_for_correct_password()
    {
        using var session = new ApiSession(factory);

        var problem = await LockAsync(session, Demo.KhaiThac);

        var retryAfter = Expect.RetryAfterSeconds(problem);
        // Tính từ LockoutEnd (15 phút), vừa mới khoá nên còn gần trọn 15 phút.
        Assert.InRange(retryAfter, LockoutSeconds - 120, LockoutSeconds);
        Assert.Null(session.Cookie("dvp.auth"));
    }

    [Fact]
    public async Task Wrong_current_password_on_change_password_locks_like_login()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.Bgd, factory.DemoPassword);

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            using var wrong = await session.PostAsync("/api/auth/change-password",
                new { currentPassword = $"sai-mat-khau-{attempt}", newPassword = Secrets.NewPassword() });
            await Expect.ValidationError(wrong, "currentPassword");
        }
        // Lần sai thứ 5 làm khoá; như login, chỉ đòi lỗi, không đòi mã cụ thể.
        using (var fifth = await session.PostAsync("/api/auth/change-password",
                   new { currentPassword = "sai-mat-khau-5", newPassword = Secrets.NewPassword() }))
            Assert.False(fifth.IsSuccessStatusCode);

        // Đã khoá thì kể cả mật khẩu hiện tại đúng cũng nhận locked_out; bộ đếm dùng chung với login.
        using var correct = await session.PostAsync("/api/auth/change-password",
            new { currentPassword = factory.DemoPassword, newPassword = Secrets.NewPassword() });
        var problem = await Expect.Problem(correct, HttpStatusCode.Unauthorized, "locked_out");
        Assert.InRange(Expect.RetryAfterSeconds(problem), LockoutSeconds - 120, LockoutSeconds);

        using var other = new ApiSession(factory);
        using var login = await other.PostLoginAsync(Demo.Bgd, factory.DemoPassword);
        await Expect.Problem(login, HttpStatusCode.Unauthorized, "locked_out");
    }

    [Fact]
    public async Task Concurrent_wrong_passwords_still_lock_account()
    {
        // Host riêng: bộ đếm khoá tạm của bgd không dính tới test khác trong lớp.
        await using var isolated = new DvpApiFactory();
        using var session = new ApiSession(isolated);

        // 10 lần sai gửi cùng lúc: nếu bộ đếm đọc-rồi-ghi không an toàn, các lần ghi đè nhau và không bao giờ đủ 5.
        var attempts = await Task.WhenAll(Enumerable.Range(1, 10).Select(i => session.PostLoginAsync(Demo.Bgd, $"sai-song-song-{i}")));
        Assert.All(attempts, r => Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode));
        foreach (var r in attempts) r.Dispose();

        using var correct = await session.PostLoginAsync(Demo.Bgd, isolated.DemoPassword);
        var problem = await Expect.Problem(correct, HttpStatusCode.Unauthorized, "locked_out");
        Expect.RetryAfterSeconds(problem);
    }

    [Fact]
    public async Task Reset_password_lifts_temporary_lockout()
    {
        using var session = new ApiSession(factory);
        await LockAsync(session, Demo.NhanSu);
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        Assert.Equal("locked", (string?)(await admin.UserAsync(Demo.NhanSu))["status"]);

        using var reset = await admin.Session.PostAsync($"/api/admin/users/{await admin.UserIdAsync(Demo.NhanSu)}/reset-password");
        await Expect.Status(reset, HttpStatusCode.OK);
        var temporary = (string)(await Json.ReadObjectAsync(reset))["temporaryPassword"]!;

        var summary = await admin.UserAsync(Demo.NhanSu);
        Assert.Equal("active", (string?)summary["status"]);
        Assert.True((bool)summary["mustChangePassword"]!);
        // Mật khẩu tạm dùng được ngay, không phải chờ hết 15 phút.
        var me = await session.LoginAsync(Demo.NhanSu, temporary);
        Assert.True((bool)me["mustChangePassword"]!);
    }

    [Fact]
    public async Task Unknown_user_never_locks_and_looks_like_wrong_password()
    {
        using var session = new ApiSession(factory);
        using var wrongPassword = await session.PostLoginAsync(Demo.TaiChinh, "sai-mat-khau-x");
        var reference = await Expect.Problem(wrongPassword, HttpStatusCode.Unauthorized, "invalid_credentials");

        for (var attempt = 1; attempt <= 6; attempt++)
        {
            using var response = await session.PostLoginAsync("khong.co.ai", "sai-mat-khau-x");
            var problem = await Expect.Problem(response, HttpStatusCode.Unauthorized, "invalid_credentials");
            Assert.Equal((string?)reference["title"], (string?)problem["title"]);
        }
    }

    [Fact]
    public async Task Disabled_is_reported_only_for_correct_password_and_enable_restores_access()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var id = await admin.UserIdAsync(Demo.KyThuat);
        using (var disable = await admin.Session.PostAsync($"/api/admin/users/{id}/disable"))
            await Expect.Status(disable, HttpStatusCode.NoContent);
        Assert.Equal("disabled", (string?)(await admin.UserAsync(Demo.KyThuat))["status"]);

        using var session = new ApiSession(factory);
        using (var wrong = await session.PostLoginAsync(Demo.KyThuat, "sai-mat-khau-y"))
            await Expect.Problem(wrong, HttpStatusCode.Unauthorized, "invalid_credentials");
        using (var correct = await session.PostLoginAsync(Demo.KyThuat, factory.DemoPassword))
            await Expect.Problem(correct, HttpStatusCode.Unauthorized, "disabled");

        using (var enable = await admin.Session.PostAsync($"/api/admin/users/{id}/enable"))
            await Expect.Status(enable, HttpStatusCode.NoContent);
        await session.LoginAsync(Demo.KyThuat, factory.DemoPassword);
    }
}
