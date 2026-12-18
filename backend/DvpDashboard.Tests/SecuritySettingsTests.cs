using System.Net;
using System.Text.Json.Nodes;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests;

/// <summary>
/// Test bắt buộc v1.16 #1 (contract mục 18.1): cài đặt bảo mật. Cài đặt là toàn cục, nên mỗi test có host và DB riêng.
/// </summary>
public sealed class SecuritySettingsTests
{
    private const string Url = "/api/admin/settings";

    /// <summary>API với đồng hồ giả: hạn cookie tính theo TimeProvider trong DI, nên tiến đồng hồ là phiên "già" đi mà không phải chờ.</summary>
    private sealed class ClockedApiFactory : DvpApiFactory
    {
        public ManualClock Clock { get; } = ManualClock.BeforeNow();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(Clock));
        }
    }

    private static object Body(JsonObject current, int? sessionMinutes = null, bool? slidingSession = null, int? lockoutAttempts = null,
        int? lockoutMinutes = null) => new
    {
        sessionMinutes = sessionMinutes ?? (int)current["sessionMinutes"]!,
        slidingSession = slidingSession ?? (bool)current["slidingSession"]!,
        lockoutAttempts = lockoutAttempts ?? (int)current["lockoutAttempts"]!,
        lockoutMinutes = lockoutMinutes ?? (int)current["lockoutMinutes"]!,
        concurrencyStamp = (string?)current["concurrencyStamp"],
    };

    /// <summary>Đọc cài đặt hiện tại rồi lưu, chỉ đổi các trường truyền vào.</summary>
    private static async Task<JsonObject> SaveAsync(ApiSession admin, int? sessionMinutes = null, bool? slidingSession = null,
        int? lockoutAttempts = null, int? lockoutMinutes = null)
    {
        var current = await admin.GetObjectAsync(Url);
        using var response = await admin.PutAsync(Url, Body(current, sessionMinutes, slidingSession, lockoutAttempts, lockoutMinutes));
        await Expect.Status(response, HttpStatusCode.OK);
        return await Json.ReadObjectAsync(response);
    }

    private static async Task<HttpStatusCode> MeStatusAsync(ApiSession session)
    {
        using var response = await session.GetAsync("/api/auth/me");
        return response.StatusCode;
    }

    [Fact]
    public async Task Defaults_validation_per_field_stale_stamp_and_audit()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;

        // Chưa ai lưu: mặc định bằng giá trị trước v1.16, updatedAt/updatedBy null.
        var defaults = await admin.Session.GetObjectAsync(Url);
        Assert.Equal(60, (int)defaults["sessionMinutes"]!);
        Assert.True((bool)defaults["slidingSession"]!);
        Assert.Equal(5, (int)defaults["lockoutAttempts"]!);
        Assert.Equal(15, (int)defaults["lockoutMinutes"]!);
        Assert.Null(defaults["updatedAt"]);
        Assert.Null(defaults["updatedBy"]);
        var stamp = (string?)defaults["concurrencyStamp"];
        Assert.False(string.IsNullOrWhiteSpace(stamp));

        // Mỗi trường sai (ngoài miền hoặc thiếu) → 400 đúng trường đó, các trường khác không bị báo.
        var cases = new (string Field, object Body)[]
        {
            ("sessionMinutes", new { sessionMinutes = 14, slidingSession = true, lockoutAttempts = 5, lockoutMinutes = 15, concurrencyStamp = stamp }),
            ("sessionMinutes", new { sessionMinutes = 481, slidingSession = true, lockoutAttempts = 5, lockoutMinutes = 15, concurrencyStamp = stamp }),
            ("sessionMinutes", new { slidingSession = true, lockoutAttempts = 5, lockoutMinutes = 15, concurrencyStamp = stamp }),
            ("slidingSession", new { sessionMinutes = 60, lockoutAttempts = 5, lockoutMinutes = 15, concurrencyStamp = stamp }),
            ("lockoutAttempts", new { sessionMinutes = 60, slidingSession = true, lockoutAttempts = 2, lockoutMinutes = 15, concurrencyStamp = stamp }),
            ("lockoutAttempts", new { sessionMinutes = 60, slidingSession = true, lockoutAttempts = 11, lockoutMinutes = 15, concurrencyStamp = stamp }),
            ("lockoutMinutes", new { sessionMinutes = 60, slidingSession = true, lockoutAttempts = 5, lockoutMinutes = 4, concurrencyStamp = stamp }),
            ("lockoutMinutes", new { sessionMinutes = 60, slidingSession = true, lockoutAttempts = 5, lockoutMinutes = 61, concurrencyStamp = stamp }),
            ("concurrencyStamp", new { sessionMinutes = 60, slidingSession = true, lockoutAttempts = 5, lockoutMinutes = 15 }),
        };
        foreach (var (field, body) in cases)
        {
            using var response = await admin.Session.PutAsync(Url, body);
            var problem = await Expect.ValidationError(response, field);
            Assert.Equal([field], problem["errors"]!.AsObject().Select(e => e.Key));
        }
        // Biên trong miền thì được.
        var edges = await SaveAsync(admin.Session, sessionMinutes: 480, lockoutAttempts: 10, lockoutMinutes: 60);
        Assert.Equal(480, (int)edges["sessionMinutes"]!);
        await SaveAsync(admin.Session, sessionMinutes: 15, lockoutAttempts: 3, lockoutMinutes: 5);
        await SaveAsync(admin.Session, sessionMinutes: 60, lockoutAttempts: 5, lockoutMinutes: 15);

        // Lưu: trả bản mới với người sửa và stamp mới; stamp cũ (form mở từ trước) → 409, cài đặt giữ nguyên.
        var saved = await SaveAsync(admin.Session, sessionMinutes: 30, lockoutAttempts: 3);
        Assert.Equal(30, (int)saved["sessionMinutes"]!);
        Assert.Equal(3, (int)saved["lockoutAttempts"]!);
        Assert.Equal(Demo.Admin, (string?)saved["updatedBy"]);
        Assert.False(string.IsNullOrWhiteSpace((string?)saved["updatedAt"]));
        Assert.NotEqual(stamp, (string?)saved["concurrencyStamp"]);
        using (var stale = await admin.Session.PutAsync(Url, Body(defaults, sessionMinutes: 90)))
            await Expect.Problem(stale, HttpStatusCode.Conflict, "concurrency_conflict");
        var reread = await admin.Session.GetObjectAsync(Url);
        Assert.Equal(30, (int)reread["sessionMinutes"]!);
        Assert.Equal((string?)saved["concurrencyStamp"], (string?)reread["concurrencyStamp"]);

        // Nhật ký: giá trị cũ → mới của trường đổi.
        var audit = await admin.Session.GetObjectAsync("/api/admin/audit?action=settings.update&pageSize=100");
        var details = Json.Objects(audit["items"]).Select(i => (string)i["detail"]!).ToList();
        Assert.Contains("Hết phiên: 60 → 30 phút; Khoá sau: 5 → 3 lần", details);
        Assert.All(Json.Objects(audit["items"]), i => Assert.Equal(Demo.Admin, (string?)i["userName"]));
    }

    [Fact]
    public async Task Lockout_attempts_and_minutes_apply_to_the_next_wrong_password()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await SaveAsync(admin.Session, lockoutAttempts: 3, lockoutMinutes: 5);

        using var session = new ApiSession(factory);
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            using var wrong = await session.PostLoginAsync(Demo.Bgd, $"sai-mat-khau-{attempt}");
            await Expect.Problem(wrong, HttpStatusCode.Unauthorized, "invalid_credentials");
        }
        using (var third = await session.PostLoginAsync(Demo.Bgd, "sai-mat-khau-3"))
            await Expect.Status(third, HttpStatusCode.Unauthorized);

        using var correct = await session.PostLoginAsync(Demo.Bgd, factory.DemoPassword);
        var problem = await Expect.Problem(correct, HttpStatusCode.Unauthorized, "locked_out");
        Assert.InRange(Expect.RetryAfterSeconds(problem), 5 * 60 - 120, 5 * 60);

        var locked = await admin.Session.GetObjectAsync($"/api/admin/audit?action=login.locked&user={Demo.Bgd}");
        Assert.Contains(Json.Objects(locked["items"]), i => ((string?)i["detail"])?.Contains("3 lần") == true);

        // Tài khoản khác: 2 lần sai chưa khoá (đối chứng: luật cũ 5 lần không còn, luật mới 3 lần chưa tới).
        using var other = new ApiSession(factory);
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            using var wrong = await other.PostLoginAsync(Demo.TaiChinh, $"sai-{attempt}");
            await Expect.Problem(wrong, HttpStatusCode.Unauthorized, "invalid_credentials");
        }
        await other.LoginAsync(Demo.TaiChinh, factory.DemoPassword);
    }

    [Fact]
    public async Task Session_minutes_apply_to_cookies_issued_after_saving()
    {
        await using var factory = new ClockedApiFactory();
        using var before = new ApiSession(factory);
        await before.LoginAsync(Demo.Bgd, factory.DemoPassword); // cấp khi còn mặc định 60 phút

        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await SaveAsync(admin.Session, sessionMinutes: 15);

        using var after = new ApiSession(factory);
        await after.LoginAsync(Demo.TaiChinh, factory.DemoPassword);
        Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(after));

        factory.Clock.Advance(TimeSpan.FromMinutes(16));
        // Cookie cấp sau khi lưu hết hạn sau 15 phút không dùng; cookie cấp trước vẫn giữ hạn cũ (contract cho phép).
        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(after));
        Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(before));
    }

    [Fact]
    public async Task Non_sliding_session_expires_on_time_even_while_in_use()
    {
        await using var factory = new ClockedApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await SaveAsync(admin.Session, sessionMinutes: 60, slidingSession: false);

        using var fixedSession = new ApiSession(factory);
        await fixedSession.LoginAsync(Demo.Bgd, factory.DemoPassword);
        // Đang dùng liên tục (mỗi 20 phút, quá khoảng làm mới claims): không gia hạn, hết đúng 60 phút sau đăng nhập.
        for (var minute = 20; minute <= 40; minute += 20)
        {
            factory.Clock.Advance(TimeSpan.FromMinutes(20));
            Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(fixedSession));
        }
        factory.Clock.Advance(TimeSpan.FromMinutes(21));
        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(fixedSession));

        // Đối chứng: bật lại trượt, phiên mới dùng cùng nhịp đó thì vẫn còn sau 61 phút.
        var admin2 = await AdminApi.LoginAsync(factory);
        using var __ = admin2.Session;
        await SaveAsync(admin2.Session, slidingSession: true);
        using var sliding = new ApiSession(factory);
        await sliding.LoginAsync(Demo.TaiChinh, factory.DemoPassword);
        for (var minute = 20; minute <= 40; minute += 20)
        {
            factory.Clock.Advance(TimeSpan.FromMinutes(20));
            Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(sliding));
        }
        factory.Clock.Advance(TimeSpan.FromMinutes(21));
        Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(sliding));
    }

    /// <summary>
    /// VAN_DIJK M2: phiên cấp khi còn trượt, sau đó admin tắt trượt. Phiên đó thôi được gia hạn: hết đúng 60 phút sau đăng nhập dù đang dùng.
    /// Cookie có 2 đường cấp lại, mỗi lần chạy kiểm 1 đường: làm mới claims 60 giây (mặc định) đi qua SecurityStampVerified; làm mới claims
    /// rất thưa (1 ngày) thì chỉ còn gia hạn trượt của cookie (OnCheckSlidingExpiration).
    /// </summary>
    [Theory]
    [InlineData(60)]
    [InlineData(24 * 3600)]
    public async Task Sliding_turned_off_after_login_stops_extending_existing_session(int claimsRefreshSeconds)
    {
        await using var factory = new ClockedApiFactory { ClaimsRefreshSeconds = claimsRefreshSeconds };
        using var bgd = new ApiSession(factory);
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await SaveAsync(admin.Session, sessionMinutes: 60, slidingSession: false);

        for (var i = 0; i < 4; i++)
        {
            factory.Clock.Advance(TimeSpan.FromMinutes(14));
            Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(bgd)); // phút 14, 28, 42, 56
        }
        factory.Clock.Advance(TimeSpan.FromMinutes(5)); // phút 61
        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(bgd));
    }

    [Fact]
    public async Task Settings_need_admin_settings_permission()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        // Có mọi quyền quản trị khác, trừ admin:settings.
        await admin.CreateRoleAsync("Quản trị thiếu cài đặt", "admin:users", "admin:roles", "admin:audit", "admin:org", "admin:groups");
        var (_, temporary, _) = await admin.CreateUserAsync("ql.thieu", null, "Quản trị thiếu cài đặt");
        using var partial = (await AdminApi.ActivateAsync(factory, "ql.thieu", temporary)).Session;
        using var bgd = new ApiSession(factory);
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);

        var current = await admin.Session.GetObjectAsync(Url);
        foreach (var session in new[] { partial, bgd })
        {
            using (var get = await session.GetAsync(Url))
                await Expect.Problem(get, HttpStatusCode.Forbidden, "forbidden");
            using (var put = await session.PutAsync(Url, Body(current, sessionMinutes: 15)))
                await Expect.Problem(put, HttpStatusCode.Forbidden, "forbidden");
        }
        Assert.Equal(60, (int)(await admin.Session.GetObjectAsync(Url))["sessionMinutes"]!);
    }
}
