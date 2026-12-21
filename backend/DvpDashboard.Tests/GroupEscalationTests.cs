using System.Net;
using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests;

/// <summary>
/// Test bắt buộc v1.16 #4 (contract mục 18.5 "Chống leo thang"): quyền quản trị (admin:*) chỉ đi qua vai trò gán thẳng, không bao giờ
/// qua nhóm. Mỗi test có host và DB riêng: một luật hỏng không lan sang test khác.
/// </summary>
public sealed class GroupEscalationTests
{
    private const string AuditRole = "Kiểm soát nhật ký";
    private const string GroupRole = "Quản lý nhóm";

    /// <summary>Tài khoản chỉ có admin:groups (vai trò thường, không phải vai trò hệ thống), đã đổi mật khẩu tạm.</summary>
    private static async Task<AdminApi> GroupManagerAsync(DvpApiFactory factory, AdminApi admin, string userName = "ql.nhom")
    {
        await admin.CreateRoleAsync(GroupRole, "admin:groups");
        var (_, temporary, _) = await admin.CreateUserAsync(userName, null, GroupRole);
        return new AdminApi((await AdminApi.ActivateAsync(factory, userName, temporary)).Session);
    }

    [Fact]
    public async Task Group_cannot_carry_a_role_with_admin_permission_even_for_system_admin()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateRoleAsync(AuditRole, "admin:audit");

        using (var create = await admin.CreateGroupAsync("Nhóm lén", [AuditRole], [Demo.Bgd]))
            await Expect.Problem(create, HttpStatusCode.Conflict, "group_admin_role");
        using (var system = await admin.CreateGroupAsync("Nhóm lén 2", [Demo.SystemRole], [Demo.Bgd]))
            await Expect.Problem(system, HttpStatusCode.Conflict, "group_admin_role");
        Assert.Empty(await admin.GroupsAsync());

        // Sửa nhóm có sẵn để gắn vai trò quản trị: cũng 409, nhóm giữ nguyên.
        await admin.CreateGroupOkAsync("Trực ca", ["Khai thác"], [Demo.Bgd]);
        using (var update = await admin.UpdateGroupAsync("Trực ca", roleNames: ["Khai thác", AuditRole]))
            await Expect.Problem(update, HttpStatusCode.Conflict, "group_admin_role");
        Assert.Equal(["Khai thác"], Json.Objects((await admin.GroupAsync("Trực ca"))["roles"]).Select(r => (string)r["name"]!));

        using var bgd = new ApiSession(factory);
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
        Assert.Empty(Json.Strings((await bgd.MeAsync())["admin"]));
    }

    [Fact]
    public async Task Admin_permission_cannot_be_added_to_a_role_attached_to_a_group()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateRoleAsync("Vai trò nhóm", "container.tp_mix.view");
        await admin.CreateGroupOkAsync("Nhóm IT", ["Vai trò nhóm"], [Demo.Bgd]);

        foreach (var code in new[] { "admin:audit", "admin:users", "admin:settings", "admin:org", "admin:groups" })
        {
            using var grant = await admin.UpdateRoleAsync("Vai trò nhóm", permissions: ["container.tp_mix.view", code]);
            await Expect.Problem(grant, HttpStatusCode.Conflict, "role_in_group");
        }
        Assert.Equal(["container.tp_mix.view"], Json.Strings((await admin.RoleAsync("Vai trò nhóm"))["permissions"]));

        // Quyền số liệu thì vẫn sửa được.
        using (var data = await admin.UpdateRoleAsync("Vai trò nhóm", permissions: ["container.tp_mix.view", "finance.fn_revenue.view"]))
            await Expect.Status(data, HttpStatusCode.OK);
        // Gỡ vai trò khỏi nhóm thì thêm quyền quản trị được như mọi vai trò khác.
        using (var detach = await admin.UpdateGroupAsync("Nhóm IT", roleNames: []))
            await Expect.Status(detach, HttpStatusCode.OK);
        using (var after = await admin.UpdateRoleAsync("Vai trò nhóm", permissions: ["container.tp_mix.view", "admin:audit"]))
            await Expect.Status(after, HttpStatusCode.OK);
    }

    [Fact]
    public async Task Group_manager_without_system_role_cannot_add_or_remove_admin_accounts()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var manager = await GroupManagerAsync(factory, admin);
        using var __ = manager.Session;

        // Tạo nhóm có tài khoản quản trị: 403, không tạo gì.
        using (var create = await manager.CreateGroupAsync("Nhóm có admin", ["Khai thác"], [Demo.Admin], lookup: admin))
            await Expect.Problem(create, HttpStatusCode.Forbidden, "forbidden");
        Assert.Empty(await admin.GroupsAsync());

        // Tài khoản thường thì được.
        using (var ordinary = await manager.CreateGroupAsync("Trực ca", ["Khai thác"], [Demo.TaiChinh], lookup: admin))
            await Expect.Status(ordinary, HttpStatusCode.Created);

        // Thêm tài khoản quản trị (kể cả chính mình: admin:groups cũng là quyền admin:*) vào nhóm: 403.
        using (var addAdmin = await manager.UpdateGroupAsync("Trực ca", userNames: [Demo.TaiChinh, Demo.Admin], lookup: admin))
            await Expect.Problem(addAdmin, HttpStatusCode.Forbidden, "forbidden");
        using (var addSelf = await manager.UpdateGroupAsync("Trực ca", userNames: [Demo.TaiChinh, "ql.nhom"], lookup: admin))
            await Expect.Problem(addSelf, HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal([Demo.TaiChinh], Json.Objects((await admin.GroupAsync("Trực ca"))["members"]).Select(m => (string)m["userName"]!));

        // Quản trị hệ thống thêm được; sau đó người chỉ có admin:groups không bỏ ra được, không xoá được nhóm đang có tài khoản đó.
        using (var bySystem = await admin.UpdateGroupAsync("Trực ca", userNames: [Demo.TaiChinh, Demo.Admin]))
            await Expect.Status(bySystem, HttpStatusCode.OK);
        using (var remove = await manager.UpdateGroupAsync("Trực ca", userNames: [Demo.TaiChinh], lookup: admin))
            await Expect.Problem(remove, HttpStatusCode.Forbidden, "forbidden");
        var groupId = (string)(await admin.GroupAsync("Trực ca"))["id"]!;
        using (var delete = await manager.Session.DeleteAsync($"/api/admin/groups/{groupId}"))
            await Expect.Problem(delete, HttpStatusCode.Forbidden, "forbidden");

        // Đổi vai trò của nhóm, giữ nguyên thành viên (có admin): không thêm/bỏ ai nên được.
        using (var roles = await manager.UpdateGroupAsync("Trực ca", roleNames: ["Khai thác", "Tài chính – Kế toán"], lookup: admin))
            await Expect.Status(roles, HttpStatusCode.OK);
        Assert.Equal([Demo.Admin, Demo.TaiChinh],
            Json.Objects((await admin.GroupAsync("Trực ca"))["members"]).Select(m => (string)m["userName"]!).Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// Phòng thủ nhiều lớp: kể cả khi DB bị sửa tay để nhóm mang vai trò quản trị (luật 409 bị vượt), quyền admin:* và "vai trò hệ thống"
    /// vẫn chỉ tính theo vai trò gán thẳng. Thành viên nhóm không có admin trong phiên, không thao tác được như quản trị hệ thống.
    /// </summary>
    [Fact]
    public async Task Admin_role_slipped_into_a_group_grants_nothing()
    {
        await using var factory = new FastClaimsRefreshFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var manager = await GroupManagerAsync(factory, admin);
        using var __ = manager.Session;
        await admin.CreateGroupOkAsync("Nhóm thường", ["Khai thác"], ["ql.nhom"]);

        // Sửa tay DB: gắn vai trò hệ thống vào nhóm.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
            var groupId = await db.Groups.Where(g => g.Name == "Nhóm thường").Select(g => g.Id).SingleAsync();
            var systemRoleId = await db.Roles.Where(r => r.IsSystem).Select(r => r.Id).FirstAsync();
            db.GroupRoles.Add(new GroupRole { GroupId = groupId, RoleId = systemRoleId });
            await db.SaveChangesAsync();
        }

        // Claims làm mới (0 giây): vẫn chỉ có admin:groups gán thẳng.
        var me = await manager.Session.MeAsync();
        Assert.Equal(["groups"], Json.Strings(me["admin"]));
        Assert.DoesNotContain(Json.Strings(me["permissions"]), p => p is "admin:users" or "admin:roles" or "admin:audit" or "admin:settings");
        // GET /api/admin/users mở cho admin:groups (v1.16), nên thử endpoint chỉ quyền khác mới vào được.
        using (var audit = await manager.Session.GetAsync("/api/admin/audit"))
            await Expect.Problem(audit, HttpStatusCode.Forbidden, "forbidden");
        using (var settings = await manager.Session.GetAsync("/api/admin/settings"))
            await Expect.Problem(settings, HttpStatusCode.Forbidden, "forbidden");
        using (var createUser = await manager.Session.PostAsync("/api/admin/users",
                   new { userName = "lach.qua.nhom", fullName = "Lách qua nhóm", departmentCode = (string?)null, roleIds = Array.Empty<string>() }))
            await Expect.Problem(createUser, HttpStatusCode.Forbidden, "forbidden");

        // "Giữ vai trò hệ thống" cũng chỉ tính gán thẳng: thêm tài khoản quản trị vào nhóm vẫn 403.
        using (var addAdmin = await manager.UpdateGroupAsync("Nhóm thường", roleNames: ["Khai thác"], userNames: ["ql.nhom", Demo.Admin], lookup: admin))
            await Expect.Problem(addAdmin, HttpStatusCode.Forbidden, "forbidden");
    }

    /// <summary>
    /// v1.16 (18.5): người chỉ có admin:groups đọc được danh sách tài khoản và vai trò để chọn trong form nhóm, nhưng mọi thao tác ghi
    /// tài khoản/vai trò vẫn cần admin:users/admin:roles như mục 6.
    /// </summary>
    [Fact]
    public async Task Group_manager_reads_users_and_roles_but_cannot_write_them()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var manager = await GroupManagerAsync(factory, admin);
        using var __ = manager.Session;

        // Đọc: 200, cùng dữ liệu như quản trị hệ thống thấy.
        Assert.Equal((await admin.Session.GetArrayAsync("/api/admin/users")).Count, (await manager.Session.GetArrayAsync("/api/admin/users")).Count);
        Assert.Equal((await admin.RolesAsync()).Count, (await manager.RolesAsync()).Count);
        // Đủ để tự tra id khi tạo nhóm, không cần phiên quản trị khác.
        using (var create = await manager.CreateGroupAsync("Tự chọn", ["Khai thác"], [Demo.TaiChinh]))
            await Expect.Status(create, HttpStatusCode.Created);

        // Ghi tài khoản: 403, không đổi gì.
        var khaiThacId = await admin.RoleIdAsync("Khai thác");
        using (var createUser = await manager.Session.PostAsync("/api/admin/users",
                   new { userName = "nv.moi", fullName = "Nhân viên mới", departmentCode = "KTCT", roleIds = new[] { khaiThacId } }))
            await Expect.Problem(createUser, HttpStatusCode.Forbidden, "forbidden");
        using (var updateUser = await manager.UpdateUserAsync(Demo.TaiChinh, roleNames: ["Khai thác"]))
            await Expect.Problem(updateUser, HttpStatusCode.Forbidden, "forbidden");
        Assert.DoesNotContain(Json.Objects(await admin.Session.GetArrayAsync("/api/admin/users")), u => (string?)u["userName"] == "nv.moi");
        Assert.DoesNotContain("Khai thác", Json.Objects((await admin.UserAsync(Demo.TaiChinh))["roles"]).Select(r => (string)r["name"]!));

        // Ghi vai trò: 403, không đổi gì. Kể cả tự nâng vai trò của chính mình.
        using (var createRole = await manager.Session.PostAsync("/api/admin/roles",
                   new { name = "Vai trò lén", description = "", permissions = new[] { "container.tp_mix.view" } }))
            await Expect.Problem(createRole, HttpStatusCode.Forbidden, "forbidden");
        using (var updateRole = await manager.UpdateRoleAsync(GroupRole, permissions: ["admin:groups", "admin:users"]))
            await Expect.Problem(updateRole, HttpStatusCode.Forbidden, "forbidden");
        var roleId = await admin.RoleIdAsync("Khai thác");
        using (var deleteRole = await manager.Session.DeleteAsync($"/api/admin/roles/{roleId}"))
            await Expect.Problem(deleteRole, HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal(["admin:groups"], Json.Strings((await admin.RoleAsync(GroupRole))["permissions"]));
        Assert.DoesNotContain(Json.Objects(await admin.RolesAsync()), r => (string?)r["name"] == "Vai trò lén");
    }
}
