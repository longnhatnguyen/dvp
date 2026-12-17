using System.Net;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// VAN_DIJK I1 (contract mục 6, 409 <c>temporary_password</c>): người chỉ có admin:users biết mật khẩu tạm của tài khoản họ tạo
/// hoặc đặt lại. Nếu tài khoản đó được cấp quyền admin:* trước khi người dùng tự đổi mật khẩu, người kia đăng nhập thay là có
/// quyền quản trị. Cấp quyền admin:* cho tài khoản có mật khẩu do người không giữ vai trò hệ thống cấp bị chặn ở cả hai đường:
/// gán vai trò và thêm quyền vào vai trò. I1-bis: người dùng tự đổi mật khẩu không gỡ chặn, chỉ quản trị hệ thống đặt lại mật khẩu mới gỡ.
/// </summary>
public sealed class TemporaryPasswordEscalationTests
{
    private const string AuditRole = "Kiểm soát nhật ký";

    private static async Task<AdminApi> AssistantAsync(DvpApiFactory factory, AdminApi admin)
    {
        await admin.CreateRoleAsync("Trợ lý tài khoản", "admin:users");
        var (_, temporary, _) = await admin.CreateUserAsync("tro.ly", null, "Trợ lý tài khoản");
        var (session, _) = await AdminApi.ActivateAsync(factory, "tro.ly", temporary);
        return new AdminApi(session);
    }

    private static async Task<string[]> RoleNamesAsync(AdminApi admin, string userName) =>
        Json.Objects((await admin.UserAsync(userName))["roles"]).Select(r => (string)r["name"]!).Order(StringComparer.Ordinal).ToArray();

    [Fact]
    public async Task Admin_role_cannot_be_assigned_to_account_with_temporary_password()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateRoleAsync(AuditRole, "admin:audit");
        var assistant = await AssistantAsync(factory, admin);
        using var __ = assistant.Session;

        // Trợ lý tạo tài khoản thường và giữ mật khẩu tạm.
        var (_, temporary, _) = await assistant.CreateUserAsync("new.it", null, "Khai thác");

        // Quản trị hệ thống cấp quyền quản trị cho tài khoản đó: chặn, vai trò giữ nguyên.
        using (var audit = await admin.UpdateUserAsync("new.it", roleNames: ["Khai thác", AuditRole]))
            await Expect.Problem(audit, HttpStatusCode.Conflict, "temporary_password");
        using (var system = await admin.UpdateUserAsync("new.it", roleNames: ["Khai thác", Demo.SystemRole]))
            await Expect.Problem(system, HttpStatusCode.Conflict, "temporary_password");
        Assert.Equal(["Khai thác"], await RoleNamesAsync(admin, "new.it"));

        // Trợ lý đăng nhập bằng mật khẩu tạm: không có quyền quản trị nào.
        using (var intruder = new ApiSession(factory))
        {
            await intruder.LoginAsync("new.it", temporary);
            Assert.Empty(Json.Strings((await intruder.MeAsync())["admin"]));
        }

        // Tài khoản thường mà trợ lý vừa đặt lại mật khẩu cũng vậy.
        var kyThuatId = await assistant.UserIdAsync(Demo.KyThuat);
        using (var reset = await assistant.Session.PostAsync($"/api/admin/users/{kyThuatId}/reset-password"))
            await Expect.Status(reset, HttpStatusCode.OK);
        using (var afterReset = await admin.UpdateUserAsync(Demo.KyThuat, roleNames: ["Kỹ thuật – Cơ giới", "Trưởng đơn vị", AuditRole]))
            await Expect.Problem(afterReset, HttpStatusCode.Conflict, "temporary_password");
        // Sửa thông tin hay gán vai trò số liệu thì vẫn được.
        using (var plain = await admin.UpdateUserAsync(Demo.KyThuat, departmentCode: "CG"))
            await Expect.Status(plain, HttpStatusCode.OK);

        // Tự đổi mật khẩu không gỡ chặn (I1-bis: người đổi có thể chính là trợ lý). Quản trị hệ thống đặt lại mật khẩu thì cấp được.
        var (owner, _) = await AdminApi.ActivateAsync(factory, "new.it", temporary);
        owner.Dispose();
        using (var afterChange = await admin.UpdateUserAsync("new.it", roleNames: ["Khai thác", AuditRole]))
            await Expect.Problem(afterChange, HttpStatusCode.Conflict, "temporary_password");
        using (var reset = await admin.Session.PostAsync($"/api/admin/users/{await admin.UserIdAsync("new.it")}/reset-password"))
            await Expect.Status(reset, HttpStatusCode.OK);
        using (var granted = await admin.UpdateUserAsync("new.it", roleNames: ["Khai thác", AuditRole]))
            await Expect.Status(granted, HttpStatusCode.OK);
        Assert.Equal(["Khai thác", AuditRole], await RoleNamesAsync(admin, "new.it"));
    }

    /// <summary>
    /// I1-bis, đường tạo: trợ lý tạo tài khoản, tự đăng nhập bằng mật khẩu tạm và đổi sang mật khẩu P của mình. Cờ mật khẩu tạm
    /// đã tắt, nhưng người biết mật khẩu vẫn là trợ lý: cấp quyền quản trị (gán vai trò hay thêm quyền vào vai trò) vẫn phải bị chặn.
    /// </summary>
    [Fact]
    public async Task Admin_cannot_be_granted_to_account_created_by_assistant_even_after_password_change()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateRoleAsync(AuditRole, "admin:audit");
        await admin.CreateRoleAsync("Nhóm IT", "container.tp_mix.view");
        var assistant = await AssistantAsync(factory, admin);
        using var __ = assistant.Session;

        var (_, temporary, _) = await assistant.CreateUserAsync("new.it", null, "Nhóm IT");
        var (own, password) = await AdminApi.ActivateAsync(factory, "new.it", temporary);
        own.Dispose();

        await ExpectEscalationBlockedAsync(factory, admin, "new.it", password, "Nhóm IT");
    }

    /// <summary>I1-bis, đường đặt lại mật khẩu: như trên, nhưng trợ lý đặt lại mật khẩu một tài khoản có sẵn.</summary>
    [Fact]
    public async Task Admin_cannot_be_granted_to_account_reset_by_assistant_even_after_password_change()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateRoleAsync(AuditRole, "admin:audit");
        await admin.CreateRoleAsync("Nhóm IT", "container.tp_mix.view");
        // Tài khoản do quản trị hệ thống tạo và người dùng đã kích hoạt.
        var (targetId, first, _) = await admin.CreateUserAsync("nv.it", null, "Nhóm IT");
        (await AdminApi.ActivateAsync(factory, "nv.it", first)).Session.Dispose();
        var assistant = await AssistantAsync(factory, admin);
        using var __ = assistant.Session;

        string temporary;
        using (var reset = await assistant.Session.PostAsync($"/api/admin/users/{targetId}/reset-password"))
        {
            await Expect.Status(reset, HttpStatusCode.OK);
            temporary = (string)(await Json.ReadObjectAsync(reset))["temporaryPassword"]!;
        }
        var (own, password) = await AdminApi.ActivateAsync(factory, "nv.it", temporary);
        own.Dispose();

        await ExpectEscalationBlockedAsync(factory, admin, "nv.it", password, "Nhóm IT");
    }

    /// <summary>
    /// Mật khẩu hiện tại của tài khoản do trợ lý cấp (trợ lý biết <paramref name="knownPassword"/>). Quản trị hệ thống cấp quyền
    /// quản trị qua cả hai đường đều bị 409 và title chỉ cách gỡ; đặt lại mật khẩu bởi quản trị hệ thống thì cấp được, và mật khẩu
    /// trợ lý biết không còn dùng được.
    /// </summary>
    private static async Task ExpectEscalationBlockedAsync(DvpApiFactory factory, AdminApi admin, string userName, string knownPassword, string baseRole)
    {
        using (var assign = await admin.UpdateUserAsync(userName, roleNames: [baseRole, AuditRole]))
        {
            var problem = await Expect.Problem(assign, HttpStatusCode.Conflict, "temporary_password");
            Assert.Contains("đặt lại mật khẩu", (string)problem["title"]!, StringComparison.OrdinalIgnoreCase);
        }
        using (var system = await admin.UpdateUserAsync(userName, roleNames: [baseRole, Demo.SystemRole]))
            await Expect.Problem(system, HttpStatusCode.Conflict, "temporary_password");
        using (var viaRole = await admin.UpdateRoleAsync(baseRole, permissions: ["container.tp_mix.view", "admin:audit"]))
        {
            var problem = await Expect.Problem(viaRole, HttpStatusCode.Conflict, "temporary_password");
            Assert.Contains("đặt lại mật khẩu", (string)problem["title"]!, StringComparison.OrdinalIgnoreCase);
        }
        Assert.Equal([baseRole], await RoleNamesAsync(admin, userName));
        Assert.Equal(["container.tp_mix.view"], Json.Strings((await admin.RoleAsync(baseRole))["permissions"]));

        // Người biết mật khẩu P đăng nhập: không có quyền quản trị nào.
        using (var intruder = new ApiSession(factory))
        {
            await intruder.LoginAsync(userName, knownPassword);
            Assert.Empty(Json.Strings((await intruder.MeAsync())["admin"]));
        }

        // Quản trị hệ thống đặt lại mật khẩu: mật khẩu mới chỉ người đó biết, cấp quyền được ngay.
        var id = await admin.UserIdAsync(userName);
        using (var reset = await admin.Session.PostAsync($"/api/admin/users/{id}/reset-password"))
            await Expect.Status(reset, HttpStatusCode.OK);
        using (var granted = await admin.UpdateUserAsync(userName, roleNames: [baseRole, AuditRole]))
            await Expect.Status(granted, HttpStatusCode.OK);
        using (var stale = new ApiSession(factory))
        using (var login = await stale.PostLoginAsync(userName, knownPassword))
            await Expect.Problem(login, HttpStatusCode.Unauthorized, "invalid_credentials");
    }

    [Fact]
    public async Task Admin_permission_cannot_be_added_to_role_held_by_account_with_temporary_password()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateRoleAsync("Nhóm IT", "container.tp_mix.view");
        var assistant = await AssistantAsync(factory, admin);
        using var __ = assistant.Session;
        var (memberId, temporary, _) = await assistant.CreateUserAsync("new.it2", null, "Nhóm IT");

        using (var grant = await admin.UpdateRoleAsync("Nhóm IT", permissions: ["container.tp_mix.view", "admin:audit"]))
            await Expect.Problem(grant, HttpStatusCode.Conflict, "temporary_password");
        Assert.Equal(["container.tp_mix.view"], Json.Strings((await admin.RoleAsync("Nhóm IT"))["permissions"]));

        // Tài khoản bị khoá vẫn tính: mở khoá không đi qua bước kiểm này.
        using (var disable = await admin.Session.PostAsync($"/api/admin/users/{memberId}/disable"))
            await Expect.Status(disable, HttpStatusCode.NoContent);
        using (var whileDisabled = await admin.UpdateRoleAsync("Nhóm IT", permissions: ["container.tp_mix.view", "admin:audit"]))
            await Expect.Problem(whileDisabled, HttpStatusCode.Conflict, "temporary_password");
        using (var enable = await admin.Session.PostAsync($"/api/admin/users/{memberId}/enable"))
            await Expect.Status(enable, HttpStatusCode.NoContent);

        // Đổi quyền số liệu thì không bị chặn.
        using (var data = await admin.UpdateRoleAsync("Nhóm IT", permissions: ["container.tp_mix.view", "finance.fn_revenue.view"]))
            await Expect.Status(data, HttpStatusCode.OK);

        var (owner, _) = await AdminApi.ActivateAsync(factory, "new.it2", temporary);
        owner.Dispose();
        using (var afterChange = await admin.UpdateRoleAsync("Nhóm IT", permissions: ["container.tp_mix.view", "finance.fn_revenue.view", "admin:audit"]))
            await Expect.Problem(afterChange, HttpStatusCode.Conflict, "temporary_password");
        using (var reset = await admin.Session.PostAsync($"/api/admin/users/{memberId}/reset-password"))
            await Expect.Status(reset, HttpStatusCode.OK);
        using (var granted = await admin.UpdateRoleAsync("Nhóm IT", permissions: ["container.tp_mix.view", "finance.fn_revenue.view", "admin:audit"]))
            await Expect.Status(granted, HttpStatusCode.OK);
        Assert.Contains("admin:audit", Json.Strings((await admin.RoleAsync("Nhóm IT"))["permissions"]));
    }
}
