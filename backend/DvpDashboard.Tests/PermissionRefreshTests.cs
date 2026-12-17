using System.Net;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// Test bắt buộc #11 và các luật phiên ở contract mục 2, 6: đổi quyền có hiệu lực trên phiên cũ mà không huỷ phiên;
/// khoá tài khoản hoặc đặt lại mật khẩu thì huỷ phiên. Auth:ClaimsRefreshSeconds = 0 thay cho chờ ≤ 1 phút.
/// Mỗi test đụng một tài khoản khác nhau.
/// </summary>
public sealed class PermissionRefreshTests(FastClaimsRefreshFactory factory) : IClassFixture<FastClaimsRefreshFactory>
{
    [Fact]
    public async Task Removing_finance_permission_applies_to_existing_session()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.TaiChinh, factory.DemoPassword);
        await session.GetObjectAsync($"/api/dashboard/finance?{Demo.Nov2026}");

        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        using (var update = await admin.UpdateRoleAsync("Tài chính – Kế toán", permissions: [.. Rbac.LeavesOf("container.tp_"), .. Rbac.LeavesOf("roro.")]))
            await Expect.Status(update, HttpStatusCode.OK);

        // Cùng cookie cũ, không đăng nhập lại.
        using (var finance = await session.GetAsync($"/api/dashboard/finance?{Demo.Nov2026}"))
            await Expect.Problem(finance, HttpStatusCode.Forbidden, "forbidden_tab");
        await session.GetObjectAsync($"/api/dashboard/throughput?{Demo.Nov2026}");
        Assert.Equal(["overview", "throughput", "roro", "workforce"], Json.Strings((await session.MeAsync())["tabs"]));
    }

    [Fact]
    public async Task Changing_department_rescopes_data_without_ending_session()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.KhaiThac, factory.DemoPassword);
        Assert.Equal("KTCT", (string?)(await session.GetObjectAsync($"/api/dashboard/workforce?{Demo.Nov2026}"))["scope"]?["departmentCode"]);

        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        using (var update = await admin.UpdateUserAsync(Demo.KhaiThac, departmentCode: "KTB"))
            await Expect.Status(update, HttpStatusCode.OK);

        var workforce = await session.GetObjectAsync($"/api/dashboard/workforce?{Demo.Nov2026}");
        Assert.Equal("KTB", (string?)workforce["scope"]?["departmentCode"]);
        Assert.DoesNotContain(Json.AllStrings(workforce), s => s.Contains("Khai thác cầu tàu", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Disabling_account_ends_its_session()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.NhanSu, factory.DemoPassword);
        await session.GetObjectAsync("/api/meta");

        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        using (var disable = await admin.Session.PostAsync($"/api/admin/users/{await admin.UserIdAsync(Demo.NhanSu)}/disable"))
            await Expect.Status(disable, HttpStatusCode.NoContent);

        using var after = await session.GetAsync("/api/meta");
        await Expect.SessionRejected(after);
    }

    [Fact]
    public async Task Logout_revokes_copied_session_cookie()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.Bgd, factory.DemoPassword);
        var copied = session.Cookie("dvp.auth");
        Assert.NotNull(copied);

        using (var logout = await session.PostAsync("/api/auth/logout"))
            await Expect.Status(logout, HttpStatusCode.NoContent);

        // Cookie đã bị sao lại trước khi đăng xuất, dùng ở "máy khác".
        using var thief = new ApiSession(factory);
        thief.SetCookie("dvp.auth", copied);
        using var dashboard = await thief.GetAsync($"/api/dashboard/overview?{Demo.Nov2026}");
        await Expect.Problem(dashboard, HttpStatusCode.Unauthorized, "unauthenticated");
    }

    [Fact]
    public async Task Resetting_password_ends_session()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.KyThuat, factory.DemoPassword);
        await session.GetObjectAsync("/api/meta");

        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        using (var reset = await admin.Session.PostAsync($"/api/admin/users/{await admin.UserIdAsync(Demo.KyThuat)}/reset-password"))
            await Expect.Status(reset, HttpStatusCode.OK);

        using var after = await session.GetAsync("/api/meta");
        await Expect.Problem(after, HttpStatusCode.Unauthorized, "unauthenticated");
    }
}
