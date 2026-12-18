using System.Net;
using DvpDashboard.Tests.Infrastructure;
using Xunit.Abstractions;

namespace DvpDashboard.Tests;

/// <summary>
/// Test bắt buộc v1.16 #5 (contract mục 18.5): quyền hiệu lực = vai trò gán thẳng + vai trò của mọi nhóm. Vào nhóm, ra nhóm, xoá nhóm,
/// gỡ vai trò khỏi nhóm có hiệu lực trên phiên đang mở ở lần làm mới claims (Auth:ClaimsRefreshSeconds = 0 thay cho ≤ 1 phút).
/// Mỗi test dùng tài khoản và nhóm riêng.
/// </summary>
public sealed class GroupPermissionTests(FastClaimsRefreshFactory factory, ITestOutputHelper output) : IClassFixture<FastClaimsRefreshFactory>
{
    /// <summary>Tài khoản chỉ có vai trò Tài chính (không xem Sản lượng), đã đổi mật khẩu tạm; trả phiên đang mở.</summary>
    private async Task<ApiSession> FinanceUserAsync(AdminApi admin, string userName)
    {
        var (_, temporary, _) = await admin.CreateUserAsync(userName, null, "Tài chính – Kế toán");
        return (await AdminApi.ActivateAsync(factory, userName, temporary)).Session;
    }

    private static async Task ExpectThroughput(ApiSession session, bool visible)
    {
        using var response = await session.GetAsync($"/api/dashboard/throughput?{Demo.Nov2026}");
        if (visible) await Expect.Status(response, HttpStatusCode.OK);
        else await Expect.Problem(response, HttpStatusCode.Forbidden, "forbidden_tab");
    }

    [Fact]
    public async Task Joining_and_leaving_a_group_changes_permissions_of_open_session()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        using var session = await FinanceUserAsync(admin, "nhom.vao.ra");
        await ExpectThroughput(session, visible: false);

        await admin.CreateGroupOkAsync("Trực ca khai thác", ["Khai thác"], ["nhom.vao.ra"]);
        await ExpectThroughput(session, visible: true);
        var me = await session.MeAsync();
        Assert.Contains("throughput", Json.Strings(me["tabs"]));
        Assert.Equal(["Khai thác", "Tài chính – Kế toán"], Json.Strings(me["roles"]));
        Assert.Equal(["Trực ca khai thác"], Json.Strings(me["groups"]));
        // Vai trò qua nhóm chỉ đọc ở tài khoản; vai trò gán thẳng không đổi.
        var summary = await admin.UserAsync("nhom.vao.ra");
        Assert.Equal(["Tài chính – Kế toán"], Json.Objects(summary["roles"]).Select(r => (string)r["name"]!));
        Assert.Equal(["Trực ca khai thác"], Json.Objects(summary["groups"]).Select(g => (string)g["name"]!));

        using (var leave = await admin.UpdateGroupAsync("Trực ca khai thác", userNames: []))
            await Expect.Status(leave, HttpStatusCode.OK);
        await ExpectThroughput(session, visible: false);
        Assert.Empty(Json.Strings((await session.MeAsync())["groups"]));
        Assert.Equal(["Tài chính – Kế toán"], Json.Strings((await session.MeAsync())["roles"]));
    }

    [Fact]
    public async Task Deleting_group_or_removing_its_role_revokes_permissions()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        using var session = await FinanceUserAsync(admin, "nhom.xoa");

        var group = await admin.CreateGroupOkAsync("Nhóm sẽ xoá", ["Khai thác"], ["nhom.xoa"]);
        await ExpectThroughput(session, visible: true);
        using (var delete = await admin.Session.DeleteAsync($"/api/admin/groups/{group["id"]}"))
            await Expect.Status(delete, HttpStatusCode.NoContent);
        await ExpectThroughput(session, visible: false);

        await admin.CreateGroupOkAsync("Nhóm gỡ vai trò", ["Khai thác"], ["nhom.xoa"]);
        await ExpectThroughput(session, visible: true);
        using (var detach = await admin.UpdateGroupAsync("Nhóm gỡ vai trò", roleNames: []))
            await Expect.Status(detach, HttpStatusCode.OK);
        await ExpectThroughput(session, visible: false);
        // Phiên không bị huỷ.
        await session.GetObjectAsync("/api/meta");
    }

    [Fact]
    public async Task Changing_permissions_of_a_group_role_applies_to_members()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        using var session = await FinanceUserAsync(admin, "nhom.doi.quyen");
        await admin.CreateRoleAsync("Vai trò qua nhóm", "container.tp_mix.view");
        await admin.CreateGroupOkAsync("Nhóm đổi quyền", ["Vai trò qua nhóm"], ["nhom.doi.quyen"]);
        await ExpectThroughput(session, visible: true);

        using (var update = await admin.UpdateRoleAsync("Vai trò qua nhóm", permissions: ["container.op_dwell.view"]))
            await Expect.Status(update, HttpStatusCode.OK);
        await ExpectThroughput(session, visible: false);
        Assert.Contains("operations", Json.Strings((await session.MeAsync())["tabs"]));
    }

    [Fact]
    public async Task Role_attached_to_a_group_cannot_be_deleted()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var role = await admin.CreateRoleAsync("Vai trò chỉ ở nhóm", "container.tp_mix.view");
        await admin.CreateGroupOkAsync("Nhóm giữ vai trò", ["Vai trò chỉ ở nhóm"], []);
        Assert.Equal(1, (int?)(await admin.RoleAsync("Vai trò chỉ ở nhóm"))["groupCount"]);

        using (var delete = await admin.Session.DeleteAsync($"/api/admin/roles/{role["id"]}"))
            await Expect.Problem(delete, HttpStatusCode.Conflict, "role_in_use");

        using (var detach = await admin.UpdateGroupAsync("Nhóm giữ vai trò", roleNames: []))
            await Expect.Status(detach, HttpStatusCode.OK);
        using (var again = await admin.Session.DeleteAsync($"/api/admin/roles/{role["id"]}"))
            await Expect.Status(again, HttpStatusCode.NoContent);
    }

    /// <summary>Cookie không phình theo số nhóm: quyền trùng giữa các nhóm chỉ ghi 1 lần (contract 18.5, test 11 mục 16).</summary>
    [Fact]
    public async Task Account_in_twenty_groups_keeps_cookie_small()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var (_, temporary, _) = await admin.CreateUserAsync("nhom.hai.muoi", "KTVT", "Ban Giám đốc");
        var (first, password) = await AdminApi.ActivateAsync(factory, "nhom.hai.muoi", temporary);
        first.Dispose();
        string[] roles = ["Ban Giám đốc", "Khai thác", "Kỹ thuật – Cơ giới", "Tài chính – Kế toán", "Nhân sự"];
        for (var i = 1; i <= 20; i++)
            await admin.CreateGroupOkAsync($"Nhóm số {i:00} có tên dài để thử độ dài cookie phiên", roles, ["nhom.hai.muoi"]);

        using var fresh = new ApiSession(factory);
        using var login = await fresh.PostLoginAsync("nhom.hai.muoi", password);
        await Expect.Status(login, HttpStatusCode.OK);
        var me = await Json.ReadObjectAsync(login);
        Assert.Equal(20, Json.Strings(me["groups"]).Count);
        var permissions = Json.Strings(me["permissions"]);
        Assert.Equal(permissions.Distinct().Count(), permissions.Count);

        var cookies = login.Headers.GetValues("Set-Cookie").ToList();
        var total = cookies.Sum(c => "Set-Cookie: ".Length + c.Length + 2);
        output.WriteLine($"Set-Cookie: {cookies.Count} header, tổng {total} byte.");
        Assert.True(total < 8 * 1024, $"Set-Cookie dài {total} byte.");
    }
}
