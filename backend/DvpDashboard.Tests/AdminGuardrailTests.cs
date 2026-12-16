using System.Net;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// Test bắt buộc #10 và các ràng buộc quản trị (contract mục 6). Mỗi test có host và DB riêng:
/// nếu một guardrail hỏng (admin tự khoá được mình), hậu quả không lan sang test khác.
/// </summary>
public sealed class AdminGuardrailTests
{
    [Fact]
    public async Task Admin_cannot_disable_or_reset_own_account()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var id = await admin.UserIdAsync(Demo.Admin);

        using (var disable = await admin.Session.PostAsync($"/api/admin/users/{id}/disable"))
            await Expect.Problem(disable, HttpStatusCode.Conflict, "self_action");
        using (var reset = await admin.Session.PostAsync($"/api/admin/users/{id}/reset-password"))
            await Expect.Problem(reset, HttpStatusCode.Conflict, "self_action");

        await admin.Session.GetArrayAsync("/api/admin/users");
    }

    [Fact]
    public async Task Disabling_or_demoting_last_system_admin_returns_last_admin()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        // Người có quyền admin:users qua vai trò thường, không phải vai trò hệ thống.
        await admin.CreateRoleAsync("Trợ lý tài khoản", "admin:users");
        var (_, temporary, _) = await admin.CreateUserAsync("tro.ly", null, "Trợ lý tài khoản");
        var (assistantSession, _) = await AdminApi.ActivateAsync(factory, "tro.ly", temporary);
        using var __ = assistantSession;
        var assistant = new AdminApi(assistantSession);
        var adminId = await assistant.UserIdAsync(Demo.Admin);

        using (var disable = await assistantSession.PostAsync($"/api/admin/users/{adminId}/disable"))
            await Expect.Problem(disable, HttpStatusCode.Conflict, "last_admin");
        using (var demote = await assistant.UpdateUserAsync(Demo.Admin, roleNames: ["Trợ lý tài khoản"]))
            await Expect.Problem(demote, HttpStatusCode.Conflict, "last_admin");

        Assert.Equal("active", (string?)(await assistant.UserAsync(Demo.Admin))["status"]);
        Assert.Equal(["users", "roles", "audit"], Json.Strings((await admin.Session.MeAsync())["admin"]));
    }

    [Fact]
    public async Task System_role_cannot_be_deleted_or_lose_admin_permissions()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var role = await admin.RoleAsync(Demo.SystemRole);
        Assert.True((bool)role["system"]!);

        using (var delete = await admin.Session.DeleteAsync($"/api/admin/roles/{role["id"]}"))
            await Expect.Problem(delete, HttpStatusCode.Conflict, "system_role");
        using (var strip = await admin.Session.PutAsync($"/api/admin/roles/{role["id"]}",
                   new { name = Demo.SystemRole, description = (string?)role["description"], permissions = new[] { "admin:audit" } }))
            await Expect.Problem(strip, HttpStatusCode.Conflict, "system_role");

        var after = await admin.RoleAsync(Demo.SystemRole);
        Assert.Equal(["admin:audit", "admin:roles", "admin:users"], Json.Strings(after["permissions"]).Order());
    }

    [Fact]
    public async Task Role_in_use_cannot_be_deleted()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var role = await admin.RoleAsync("Trưởng đơn vị");
        Assert.True((int?)role["userCount"] >= 3);

        using var delete = await admin.Session.DeleteAsync($"/api/admin/roles/{role["id"]}");

        await Expect.Problem(delete, HttpStatusCode.Conflict, "role_in_use");
        await admin.RoleAsync("Trưởng đơn vị");
    }

    [Fact]
    public async Task Duplicate_user_and_role_names_conflict_case_insensitively()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var roleId = await admin.RoleIdAsync("Ban Giám đốc");

        // Server tự chuyển userName về chữ thường, nên "BGD" trùng "bgd".
        using (var user = await admin.Session.PostAsync("/api/admin/users",
                   new { userName = "BGD", fullName = "Trùng tên", departmentCode = (string?)null, roleIds = new[] { roleId } }))
            await Expect.Problem(user, HttpStatusCode.Conflict, "username_taken");
        using (var role = await admin.Session.PostAsync("/api/admin/roles",
                   new { name = "ban giám đốc", description = "", permissions = new[] { "tab:finance" } }))
            await Expect.Problem(role, HttpStatusCode.Conflict, "role_name_taken");
    }

    [Fact]
    public async Task Own_department_role_requires_department_and_workforce_scopes_are_exclusive()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var ownRoleId = await admin.RoleIdAsync("Trưởng đơn vị");

        using (var user = await admin.Session.PostAsync("/api/admin/users",
                   new { userName = "khong.phong", fullName = "Không phòng", departmentCode = (string?)null, roleIds = new[] { ownRoleId } }))
            await Expect.ValidationError(user, "departmentCode");
        using (var unknownDepartment = await admin.Session.PostAsync("/api/admin/users",
                   new { userName = "phong.la", fullName = "Phòng lạ", departmentCode = "XYZ", roleIds = new[] { ownRoleId } }))
            await Expect.ValidationError(unknownDepartment, "departmentCode");
        using (var role = await admin.Session.PostAsync("/api/admin/roles",
                   new { name = "Cả hai phạm vi", description = "", permissions = new[] { "tab:workforce:all", "tab:workforce:own" } }))
            await Expect.ValidationError(role, "permissions");
        using (var unknownPermission = await admin.Session.PostAsync("/api/admin/roles",
                   new { name = "Quyền lạ", description = "", permissions = new[] { "tab:bi-mat" } }))
            await Expect.ValidationError(unknownPermission, "permissions");
    }
}
