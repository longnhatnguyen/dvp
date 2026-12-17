using System.Net;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// VAN_DIJK C1 (contract mục 2): tài khoản đã bị khoá không bao giờ nhận được cookie mới.
/// Giữ Auth:ClaimsRefreshSeconds mặc định 60: không để việc làm mới claims liên tục che lỗi.
/// </summary>
public sealed class DisabledSessionTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    [Fact]
    public async Task Disabled_user_cannot_keep_session_by_changing_password()
    {
        Assert.Equal(60, factory.ClaimsRefreshSeconds);
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.KyThuat, factory.DemoPassword);
        await session.GetObjectAsync($"/api/dashboard/operations?{Demo.Nov2026}");

        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        using (var disable = await admin.Session.PostAsync($"/api/admin/users/{await admin.UserIdAsync(Demo.KyThuat)}/disable"))
            await Expect.Status(disable, HttpStatusCode.NoContent);

        // Kẽ hở cũ: trong 60 giây trước lần kiểm security stamp kế tiếp, người bị khoá tự đổi mật khẩu
        // và nhận cookie mới, nên giữ được phiên.
        using var change = await session.PostAsync("/api/auth/change-password",
            new { currentPassword = factory.DemoPassword, newPassword = Secrets.NewPassword() });

        await Expect.Problem(change, HttpStatusCode.Unauthorized, "disabled");
        var issued = change.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.Where(c => c.StartsWith("dvp.auth=", StringComparison.Ordinal) && !c.StartsWith("dvp.auth=;", StringComparison.Ordinal)).ToList()
            : [];
        Assert.Empty(issued);
        Assert.Null(session.Cookie("dvp.auth"));

        using var dashboard = await session.GetAsync($"/api/dashboard/operations?{Demo.Nov2026}");
        await Expect.Problem(dashboard, HttpStatusCode.Unauthorized, "unauthenticated");
        using var me = await session.GetAsync("/api/auth/me");
        await Expect.Problem(me, HttpStatusCode.Unauthorized, "unauthenticated");
    }

    [Fact]
    public async Task Disabling_takes_effect_on_the_very_next_request()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.TaiChinh, factory.DemoPassword);
        await session.GetObjectAsync($"/api/dashboard/finance?{Demo.Nov2026}");

        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        using (var disable = await admin.Session.PostAsync($"/api/admin/users/{await admin.UserIdAsync(Demo.TaiChinh)}/disable"))
            await Expect.Status(disable, HttpStatusCode.NoContent);

        // Không chờ: contract mục 2, mọi request đã đăng nhập đều kiểm trạng thái khoá.
        using var next = await session.GetAsync($"/api/dashboard/finance?{Demo.Nov2026}");
        await Expect.SessionRejected(next);
        Assert.True(Expect.ClearsSessionCookie(next), "Phiên của tài khoản bị khoá phải bị xoá cookie.");
    }

    [Fact]
    public async Task Old_cookie_after_password_change_is_rejected_without_clearing_cookie()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.NhanSu, factory.DemoPassword);
        var oldCookie = session.Cookie("dvp.auth")!;
        using (var change = await session.PostAsync("/api/auth/change-password",
                   new { currentPassword = factory.DemoPassword, newPassword = Secrets.NewPassword() }))
            await Expect.Status(change, HttpStatusCode.NoContent);

        // Cookie cũ (ví dụ một request song song gửi trước khi trình duyệt nhận cookie mới) bị từ chối,
        // nhưng không được kèm lệnh xoá dvp.auth: lệnh đó sẽ đăng xuất luôn phiên mới hợp lệ trong cùng trình duyệt.
        using var stale = new ApiSession(factory);
        stale.SetCookie("dvp.auth", oldCookie);
        using var response = await stale.GetAsync($"/api/dashboard/workforce?{Demo.Nov2026}");
        await Expect.Problem(response, HttpStatusCode.Unauthorized, "unauthenticated");
        Assert.False(Expect.ClearsSessionCookie(response), "401 vì cookie cũ không được xoá dvp.auth.");

        await session.GetObjectAsync($"/api/dashboard/workforce?{Demo.Nov2026}");
    }

    [Fact]
    public async Task Disable_racing_change_password_never_errors()
    {
        await using var isolated = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(isolated);
        using var _ = admin.Session;
        var allowed = new[] { HttpStatusCode.NoContent, HttpStatusCode.Unauthorized, HttpStatusCode.BadRequest };

        for (var i = 0; i < 20; i++)
        {
            var userName = $"dua.{i}";
            var (id, temporary, _) = await admin.CreateUserAsync(userName, null, "Khai thác");
            using var user = new ApiSession(isolated);
            await user.LoginAsync(userName, temporary);

            var disable = admin.Session.PostAsync($"/api/admin/users/{id}/disable");
            var change = user.PostAsync("/api/auth/change-password", new { currentPassword = temporary, newPassword = Secrets.NewPassword() });
            await Task.WhenAll(disable, change);

            using var d = await disable;
            using var c = await change;
            // Contract mục 6: disable chỉ có 204, kể cả khi người kia vừa đổi mật khẩu (handler tự thử lại).
            Assert.True(d.StatusCode == HttpStatusCode.NoContent, $"Lượt {i}: disable trả {(int)d.StatusCode} {await d.Content.ReadAsStringAsync()}");
            Assert.True(allowed.Contains(c.StatusCode), $"Lượt {i}: change-password trả {(int)c.StatusCode} {await c.Content.ReadAsStringAsync()}");
            // Kết thúc nào cũng phải để tài khoản ở trạng thái khoá.
            Assert.Equal("disabled", (string?)(await admin.UserAsync(userName))["status"]);
        }
    }

    [Fact]
    public async Task Freshly_disabled_admin_cannot_use_admin_actions()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var (admin2Id, temporary, _) = await admin.CreateUserAsync("quan.tri2", null, Demo.SystemRole);
        var (admin2, _) = await AdminApi.ActivateAsync(factory, "quan.tri2", temporary);
        using var __ = admin2;
        var bgdId = await admin.UserIdAsync(Demo.Bgd);

        var stolenCookie = admin2.Cookie("dvp.auth")!;
        using (var disable = await admin.Session.PostAsync($"/api/admin/users/{admin2Id}/disable"))
            await Expect.Status(disable, HttpStatusCode.NoContent);

        foreach (var url in new[] { $"/api/admin/users/{admin2Id}/enable", $"/api/admin/users/{bgdId}/disable", $"/api/admin/users/{bgdId}/reset-password" })
        {
            // Response đầu tiên xoá cookie; kẻ giữ bản sao cookie vẫn gửi lại nó cho các lần sau.
            admin2.SetCookie("dvp.auth", stolenCookie);
            using var response = await admin2.PostAsync(url);
            await Expect.SessionRejected(response);
        }
        Assert.Equal("disabled", (string?)(await admin.UserAsync("quan.tri2"))["status"]);
        Assert.Equal("active", (string?)(await admin.UserAsync(Demo.Bgd))["status"]);
        Assert.False((bool)(await admin.UserAsync(Demo.Bgd))["mustChangePassword"]!);
    }

    [Fact]
    public async Task Admin_enabling_own_active_account_is_self_action()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;

        using var enable = await admin.Session.PostAsync($"/api/admin/users/{await admin.UserIdAsync(Demo.Admin)}/enable");

        await Expect.Problem(enable, HttpStatusCode.Conflict, "self_action");
    }
}
