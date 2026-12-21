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

        // Hai luật cùng chặn: last_admin, và trợ lý không được thao tác lên tài khoản có admin:* (N1). CR7 chấp nhận cả hai mã.
        using (var disable = await assistantSession.PostAsync($"/api/admin/users/{adminId}/disable"))
        {
            var code = (string?)(await Json.ReadObjectAsync(disable))["code"];
            Assert.True((disable.StatusCode, code) is (HttpStatusCode.Conflict, "last_admin") or (HttpStatusCode.Forbidden, "forbidden"),
                $"Nhận {(int)disable.StatusCode} {code}");
        }
        // Gỡ vai trò hệ thống của chính mình khi là admin cuối cùng. (Trợ lý thì không được gỡ vai trò quản trị: 403, xem test dưới.)
        using (var demote = await admin.UpdateUserAsync(Demo.Admin, roleNames: ["Ban Giám đốc"]))
            await Expect.Problem(demote, HttpStatusCode.Conflict, "last_admin");

        Assert.Equal("active", (string?)(await assistant.UserAsync(Demo.Admin))["status"]);
        Assert.Equal(["users", "roles", "audit", "settings", "org", "groups"], Json.Strings((await admin.Session.MeAsync())["admin"]));
    }

    [Fact]
    public async Task User_admin_without_system_role_cannot_grant_or_remove_admin_roles()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateRoleAsync("Trợ lý tài khoản", "admin:users");
        var (_, temporary, _) = await admin.CreateUserAsync("tro.ly2", null, "Trợ lý tài khoản");
        var (_, ordinaryTemp, _) = await admin.CreateUserAsync("nguoi.thuong", null, "Khai thác");
        // Có admin hệ thống thứ hai: gỡ vai trò của admin không chạm last_admin, chỉ còn luật quyền quyết định.
        await admin.CreateUserAsync("quan.tri.phu", null, Demo.SystemRole);
        var (assistantSession, _) = await AdminApi.ActivateAsync(factory, "tro.ly2", temporary);
        using var __ = assistantSession;
        var assistant = new AdminApi(assistantSession);

        // Tự nâng mình, nâng người khác, tạo tài khoản mới mang vai trò hệ thống, gỡ vai trò quản trị của admin: đều 403.
        using (var self = await assistant.UpdateUserAsync("tro.ly2", roleNames: ["Trợ lý tài khoản", Demo.SystemRole]))
            await Expect.Problem(self, HttpStatusCode.Forbidden, "forbidden");
        using (var other = await assistant.UpdateUserAsync("nguoi.thuong", roleNames: ["Khai thác", Demo.SystemRole]))
            await Expect.Problem(other, HttpStatusCode.Forbidden, "forbidden");
        using (var create = await assistantSession.PostAsync("/api/admin/users", new
               {
                   userName = "qt.lau", fullName = "Quản trị lậu", departmentCode = (string?)null,
                   roleIds = new[] { await assistant.RoleIdAsync(Demo.SystemRole) },
               }))
            await Expect.Problem(create, HttpStatusCode.Forbidden, "forbidden");
        using (var demote = await assistant.UpdateUserAsync(Demo.Admin, roleNames: ["Ban Giám đốc"]))
            await Expect.Problem(demote, HttpStatusCode.Forbidden, "forbidden");

        // Vai trò không có quyền admin:* thì trợ lý gán được.
        using (var grant = await assistant.UpdateUserAsync("nguoi.thuong", roleNames: ["Khai thác", "Ban Giám đốc"]))
            await Expect.Status(grant, HttpStatusCode.OK);

        Assert.Equal(["users"], Json.Strings((await assistantSession.MeAsync())["admin"]));
        Assert.Equal(["Trợ lý tài khoản"], Json.Objects((await admin.UserAsync("tro.ly2"))["roles"]).Select(r => (string)r["name"]!));
        Assert.DoesNotContain(Demo.SystemRole, Json.Objects((await admin.UserAsync("nguoi.thuong"))["roles"]).Select(r => (string)r["name"]!));

        // Người giữ vai trò hệ thống gán được cả hai loại, sau khi người dùng tự đổi mật khẩu tạm (409 temporary_password, I1).
        (await AdminApi.ActivateAsync(factory, "nguoi.thuong", ordinaryTemp)).Session.Dispose();
        using (var bySystem = await admin.UpdateUserAsync("nguoi.thuong", roleNames: ["Khai thác", Demo.SystemRole]))
            await Expect.Status(bySystem, HttpStatusCode.OK);
        using (var assistantRole = await admin.UpdateUserAsync(Demo.Bgd, roleNames: ["Ban Giám đốc", "Trợ lý tài khoản"]))
            await Expect.Status(assistantRole, HttpStatusCode.OK);
    }

    [Fact]
    public async Task Role_admin_without_system_role_cannot_change_admin_permissions_of_roles()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateRoleAsync("Quản lý vai trò", "admin:roles");
        var (_, temporary, _) = await admin.CreateUserAsync("ql.vaitro", null, "Quản lý vai trò");
        var (session, _) = await AdminApi.ActivateAsync(factory, "ql.vaitro", temporary);
        using var __ = session;
        var roleAdmin = new AdminApi(session);

        // Tự thêm admin:audit vào vai trò của mình, hoặc cấp admin:users cho vai trò thường: 403.
        using (var self = await roleAdmin.UpdateRoleAsync("Quản lý vai trò", permissions: ["admin:roles", "admin:audit"]))
            await Expect.Problem(self, HttpStatusCode.Forbidden, "forbidden");
        using (var other = await roleAdmin.UpdateRoleAsync("Khai thác", permissions: ["container.tp_mix.view", "container.op_dwell.view", "admin:users"]))
            await Expect.Problem(other, HttpStatusCode.Forbidden, "forbidden");
        // Quyền xem số liệu thì sửa được.
        using (var data = await roleAdmin.UpdateRoleAsync("Khai thác", permissions: ["container.tp_mix.view"]))
            await Expect.Status(data, HttpStatusCode.OK);

        Assert.Equal(["admin:roles"], Json.Strings((await admin.RoleAsync("Quản lý vai trò"))["permissions"]));
        Assert.Equal(["roles"], Json.Strings((await session.MeAsync())["admin"]));
    }

    [Fact]
    public async Task User_admin_cannot_take_over_accounts_holding_admin_permissions()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateRoleAsync("Trợ lý tài khoản", "admin:users");
        await admin.CreateRoleAsync("Kiểm soát nhật ký", "admin:audit");
        var (_, assistantTemp, _) = await admin.CreateUserAsync("tro.ly3", null, "Trợ lý tài khoản");
        var (assistantSession, _) = await AdminApi.ActivateAsync(factory, "tro.ly3", assistantTemp);
        using var __ = assistantSession;
        var assistant = new AdminApi(assistantSession);

        // Đối tượng: một quản trị hệ thống, và một tài khoản chỉ có admin:audit qua vai trò thường.
        var targets = new Dictionary<string, string>();
        foreach (var (name, role) in new[] { ("quan.tri.b", Demo.SystemRole), ("kiem.soat", "Kiểm soát nhật ký") })
        {
            var (_, temp, _) = await admin.CreateUserAsync(name, null, role);
            var (s, password) = await AdminApi.ActivateAsync(factory, name, temp);
            s.Dispose();
            targets[name] = password;
        }

        foreach (var (name, password) in targets)
        {
            var target = await assistant.UserAsync(name);
            var id = (string)target["id"]!;
            // VAN_DIJK N1: đặt lại mật khẩu của quản trị rồi đăng nhập thay là leo quyền.
            foreach (var action in new[] { "reset-password", "disable", "enable" })
            {
                using var response = await assistantSession.PostAsync($"/api/admin/users/{id}/{action}");
                await Expect.Problem(response, HttpStatusCode.Forbidden, "forbidden");
            }
            using (var rename = await assistantSession.PutAsync($"/api/admin/users/{id}", new
                   {
                       fullName = "Đổi tên trái phép", departmentCode = "KTVT",
                       roleIds = Json.Objects(target["roles"]).Select(r => (string)r["id"]!).ToArray(),
                       concurrencyStamp = (string?)target["concurrencyStamp"],
                   }))
                await Expect.Problem(rename, HttpStatusCode.Forbidden, "forbidden");

            // Mật khẩu không đổi, tài khoản không bị khoá, thông tin giữ nguyên.
            using var login = new ApiSession(factory);
            await login.LoginAsync(name, password);
            var after = await admin.UserAsync(name);
            Assert.Equal("active", (string?)after["status"]);
            Assert.Equal($"Người thử {name}", (string?)after["fullName"]);
        }

        // Tài khoản thường: trợ lý làm được cả 4 thao tác.
        var kyThuatId = await assistant.UserIdAsync(Demo.KyThuat);
        using (var update = await assistant.UpdateUserAsync(Demo.KyThuat, departmentCode: "CG"))
            await Expect.Status(update, HttpStatusCode.OK);
        foreach (var (action, status) in new[] { ("disable", HttpStatusCode.NoContent), ("enable", HttpStatusCode.NoContent), ("reset-password", HttpStatusCode.OK) })
        {
            using var response = await assistantSession.PostAsync($"/api/admin/users/{kyThuatId}/{action}");
            await Expect.Status(response, status);
        }

        // Người giữ vai trò hệ thống làm được với tài khoản quản trị.
        var adminTargetId = await admin.UserIdAsync("quan.tri.b");
        using (var update = await admin.UpdateUserAsync("quan.tri.b", departmentCode: "HCNS"))
            await Expect.Status(update, HttpStatusCode.OK);
        foreach (var (action, status) in new[] { ("disable", HttpStatusCode.NoContent), ("enable", HttpStatusCode.NoContent), ("reset-password", HttpStatusCode.OK) })
        {
            using var response = await admin.Session.PostAsync($"/api/admin/users/{adminTargetId}/{action}");
            await Expect.Status(response, status);
        }
    }

    [Fact]
    public async Task Role_admin_cannot_create_edit_or_delete_roles_holding_admin_permissions()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateRoleAsync("Quản lý vai trò", "admin:roles");
        await admin.CreateRoleAsync("Kiểm soát nhật ký", "admin:audit");
        var (_, temporary, _) = await admin.CreateUserAsync("ql.vaitro2", null, "Quản lý vai trò");
        var (session, _) = await AdminApi.ActivateAsync(factory, "ql.vaitro2", temporary);
        using var __ = session;
        var roleAdmin = new AdminApi(session);

        using (var create = await session.PostAsync("/api/admin/roles",
                   new { name = "Quản trị lậu", description = "", permissions = new[] { "finance.fn_revenue.view", "admin:users" } }))
            await Expect.Problem(create, HttpStatusCode.Forbidden, "forbidden");
        // Vai trò đang có admin:*: bỏ hết quyền quản trị cũng không được (tính cả trước khi sửa), xoá cũng không.
        using (var strip = await roleAdmin.UpdateRoleAsync("Kiểm soát nhật ký", permissions: ["container.tp_mix.view"]))
            await Expect.Problem(strip, HttpStatusCode.Forbidden, "forbidden");
        using (var delete = await session.DeleteAsync($"/api/admin/roles/{await roleAdmin.RoleIdAsync("Kiểm soát nhật ký")}"))
            await Expect.Problem(delete, HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal(["admin:audit"], Json.Strings((await admin.RoleAsync("Kiểm soát nhật ký"))["permissions"]));

        // Vai trò chỉ có quyền số liệu thì tạo, sửa, xoá được.
        var created = await roleAdmin.CreateRoleAsync("Chỉ xem tài chính", "finance.fn_revenue.view");
        Assert.Equal(["finance.fn_revenue.view"], Json.Strings(created["permissions"]));
        using (var edit = await roleAdmin.UpdateRoleAsync("Chỉ xem tài chính", permissions: ["container.tp_mix.view", "finance.fn_revenue.view"]))
            await Expect.Status(edit, HttpStatusCode.OK);
        using (var remove = await session.DeleteAsync($"/api/admin/roles/{created["id"]}"))
            await Expect.Status(remove, HttpStatusCode.NoContent);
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
        using (var strip = await admin.UpdateRoleAsync(Demo.SystemRole, permissions: ["admin:audit"]))
            await Expect.Problem(strip, HttpStatusCode.Conflict, "system_role");

        var after = await admin.RoleAsync(Demo.SystemRole);
        Assert.Equal(["admin:audit", "admin:groups", "admin:org", "admin:roles", "admin:settings", "admin:users", "data.sync", "data.targets", "gate.scan"],
            Json.Strings(after["permissions"]).Order(StringComparer.Ordinal));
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
                   new { name = "ban giám đốc", description = "", permissions = new[] { "finance.fn_revenue.view" } }))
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
                   new { name = "Cả hai phạm vi", description = "", permissions = new[] { "hr.scope.all", "hr.scope.own" } }))
            await Expect.ValidationError(role, "permissions");
        using (var unknownPermission = await admin.Session.PostAsync("/api/admin/roles",
                   new { name = "Quyền lạ", description = "", permissions = new[] { "tab:bi-mat" } }))
            await Expect.ValidationError(unknownPermission, "permissions");
    }
    [Fact]
    public async Task User_name_auto_is_reserved_for_scheduled_sync()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var roleId = await admin.RoleIdAsync("Ban Giám đốc");

        // v1.12: "auto" là người chạy của lần đồng bộ theo lịch; tài khoản thật trùng tên sẽ giả được lần chạy đó.
        foreach (var name in new[] { "auto", "AUTO", " Auto " })
        {
            using var user = await admin.Session.PostAsync("/api/admin/users",
                new { userName = name, fullName = "Giả lịch", departmentCode = (string?)null, roleIds = new[] { roleId } });
            await Expect.ValidationError(user, "userName");
        }
        using (var ok = await admin.Session.PostAsync("/api/admin/users",
                   new { userName = "auto.vt", fullName = "Tên gần giống", departmentCode = (string?)null, roleIds = new[] { roleId } }))
            Assert.True(ok.IsSuccessStatusCode);
    }
}
