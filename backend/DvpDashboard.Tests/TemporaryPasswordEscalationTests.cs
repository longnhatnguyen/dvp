using System.Net;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// VAN_DIJK I1 (contract mục 6, 409 <c>temporary_password</c>): người chỉ có admin:users biết mật khẩu tạm của tài khoản họ tạo
/// hoặc đặt lại. Nếu tài khoản đó được cấp quyền admin:* trước khi người dùng tự đổi mật khẩu, người kia đăng nhập thay là có
/// quyền quản trị. Cấp quyền admin:* cho tài khoản còn mật khẩu tạm bị chặn ở cả hai đường: gán vai trò và thêm quyền vào vai trò.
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

        // Người dùng tự đổi mật khẩu xong thì cấp được.
        var (owner, _) = await AdminApi.ActivateAsync(factory, "new.it", temporary);
        owner.Dispose();
        using (var granted = await admin.UpdateUserAsync("new.it", roleNames: ["Khai thác", AuditRole]))
            await Expect.Status(granted, HttpStatusCode.OK);
        Assert.Equal(["Khai thác", AuditRole], await RoleNamesAsync(admin, "new.it"));
    }

    [Fact]
    public async Task Admin_permission_cannot_be_added_to_role_held_by_account_with_temporary_password()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateRoleAsync("Nhóm IT", "tab:throughput");
        var assistant = await AssistantAsync(factory, admin);
        using var __ = assistant.Session;
        var (memberId, temporary, _) = await assistant.CreateUserAsync("new.it2", null, "Nhóm IT");

        using (var grant = await admin.UpdateRoleAsync("Nhóm IT", permissions: ["tab:throughput", "admin:audit"]))
            await Expect.Problem(grant, HttpStatusCode.Conflict, "temporary_password");
        Assert.Equal(["tab:throughput"], Json.Strings((await admin.RoleAsync("Nhóm IT"))["permissions"]));

        // Tài khoản bị khoá vẫn tính: mở khoá không đi qua bước kiểm này.
        using (var disable = await admin.Session.PostAsync($"/api/admin/users/{memberId}/disable"))
            await Expect.Status(disable, HttpStatusCode.NoContent);
        using (var whileDisabled = await admin.UpdateRoleAsync("Nhóm IT", permissions: ["tab:throughput", "admin:audit"]))
            await Expect.Problem(whileDisabled, HttpStatusCode.Conflict, "temporary_password");
        using (var enable = await admin.Session.PostAsync($"/api/admin/users/{memberId}/enable"))
            await Expect.Status(enable, HttpStatusCode.NoContent);

        // Đổi quyền số liệu thì không bị chặn.
        using (var data = await admin.UpdateRoleAsync("Nhóm IT", permissions: ["tab:throughput", "tab:finance"]))
            await Expect.Status(data, HttpStatusCode.OK);

        var (owner, _) = await AdminApi.ActivateAsync(factory, "new.it2", temporary);
        owner.Dispose();
        using (var granted = await admin.UpdateRoleAsync("Nhóm IT", permissions: ["tab:throughput", "tab:finance", "admin:audit"]))
            await Expect.Status(granted, HttpStatusCode.OK);
        Assert.Contains("admin:audit", Json.Strings((await admin.RoleAsync("Nhóm IT"))["permissions"]));
    }
}
