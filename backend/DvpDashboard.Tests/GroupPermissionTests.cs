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

    /// <summary>
    /// VAN_DIJK I1: SQL Server so id không phân biệt hoa thường, nên id viết hoa qua được bước kiểm tồn tại. Server phải lưu đúng id trong DB:
    /// không thì nhóm có thành viên nhưng form tài khoản không thấy nhóm, nhật ký ghi "thêm thành viên []", groupCount = 0.
    /// </summary>
    [Fact]
    public async Task Uppercase_ids_are_stored_as_the_canonical_ids_on_create()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateUserAsync("id.hoa1", null, "Tài chính – Kế toán");
        var userId = await admin.UserIdAsync("id.hoa1");
        await admin.CreateRoleAsync("Vai trò id hoa 1", "container.tp_mix.view");
        var roleId = await admin.RoleIdAsync("Vai trò id hoa 1");

        // Gửi cả bản viết hoa lẫn bản gốc: gộp làm 1 sau chuẩn hoá.
        using (var create = await admin.Session.PostAsync("/api/admin/groups", new
               {
                   name = "Nhóm id hoa 1", description = "",
                   roleIds = new[] { roleId.ToUpperInvariant(), roleId }, userIds = new[] { userId.ToUpperInvariant(), userId },
               }))
        {
            await Expect.Status(create, HttpStatusCode.Created);
            var body = await Json.ReadObjectAsync(create);
            Assert.Equal([roleId], Json.Objects(body["roles"]).Select(r => (string)r["id"]!));
            Assert.Equal([userId], Json.Objects(body["members"]).Select(m => (string)m["id"]!));
        }
        Assert.Equal(["Nhóm id hoa 1"], Json.Objects((await admin.UserAsync("id.hoa1"))["groups"]).Select(g => (string)g["name"]!));
        Assert.Equal(1, (int)(await admin.RoleAsync("Vai trò id hoa 1"))["groupCount"]!);
        var audit = Json.Objects((await admin.Session.GetObjectAsync("/api/admin/audit?action=group.create&pageSize=100"))["items"])
            .Select(i => (string)i["detail"]!).Single(d => d.Contains("Nhóm id hoa 1", StringComparison.Ordinal));
        Assert.Contains("vai trò [Vai trò id hoa 1]", audit);
        Assert.Contains("thành viên [id.hoa1]", audit);
    }

    [Fact]
    public async Task Uppercase_ids_on_update_are_diffed_and_logged_against_canonical_ids()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateUserAsync("id.hoa2", null, "Tài chính – Kế toán");
        var userId = await admin.UserIdAsync("id.hoa2");
        await admin.CreateRoleAsync("Vai trò id hoa 2", "container.tp_mix.view");
        var roleId = await admin.RoleIdAsync("Vai trò id hoa 2");
        await admin.CreateGroupOkAsync("Nhóm id hoa 2", [], []);

        var group = await admin.GroupAsync("Nhóm id hoa 2");
        using (var add = await admin.Session.PutAsync($"/api/admin/groups/{group["id"]}", new
               {
                   name = "Nhóm id hoa 2", description = "", roleIds = new[] { roleId.ToUpperInvariant() }, userIds = new[] { userId.ToUpperInvariant() },
                   concurrencyStamp = (string?)group["concurrencyStamp"],
               }))
            await Expect.Status(add, HttpStatusCode.OK);
        Assert.Equal(["Nhóm id hoa 2"], Json.Objects((await admin.UserAsync("id.hoa2"))["groups"]).Select(g => (string)g["name"]!));
        Assert.Equal(1, (int)(await admin.RoleAsync("Vai trò id hoa 2"))["groupCount"]!);

        // Gửi lại id chuẩn (chữ thường): không phải thay đổi, nhật ký không ghi thêm/bỏ.
        group = await admin.GroupAsync("Nhóm id hoa 2");
        using (var same = await admin.Session.PutAsync($"/api/admin/groups/{group["id"]}", new
               {
                   name = "Nhóm id hoa 2", description = "đổi mô tả", roleIds = new[] { roleId }, userIds = new[] { userId },
                   concurrencyStamp = (string?)group["concurrencyStamp"],
               }))
            await Expect.Status(same, HttpStatusCode.OK);

        var details = Json.Objects((await admin.Session.GetObjectAsync("/api/admin/audit?action=group.update&pageSize=100"))["items"])
            .Select(i => (string)i["detail"]!).Where(d => d.Contains("Nhóm id hoa 2", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, details.Count);
        Assert.Contains(details, d => d.Contains("thêm vai trò [Vai trò id hoa 2]", StringComparison.Ordinal)
            && d.Contains("thêm thành viên [id.hoa2]", StringComparison.Ordinal));
        Assert.Contains(details, d => d.Contains("chỉ sửa mô tả hoặc không đổi gì", StringComparison.Ordinal));
    }
}
