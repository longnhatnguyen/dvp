using System.Net;
using System.Text.Json.Nodes;

namespace DvpDashboard.Tests.Infrastructure;

/// <summary>Các thao tác quản trị dùng làm bước chuẩn bị trong test (contract mục 6).</summary>
public sealed class AdminApi(ApiSession session)
{
    public ApiSession Session => session;

    public static async Task<AdminApi> LoginAsync(DvpApiFactory factory, string userName = Demo.Admin, string? password = null)
    {
        var session = new ApiSession(factory);
        await session.LoginAsync(userName, password ?? factory.AdminPassword ?? factory.DemoPassword);
        return new AdminApi(session);
    }

    public Task<JsonArray> RolesAsync() => session.GetArrayAsync("/api/admin/roles");

    public async Task<JsonObject> RoleAsync(string name) =>
        Json.Objects(await RolesAsync()).SingleOrDefault(r => (string?)r["name"] == name)
        ?? throw new Xunit.Sdk.XunitException($"Không có vai trò '{name}'.");

    public async Task<string> RoleIdAsync(string name) => (string)(await RoleAsync(name))["id"]!;

    public async Task<JsonObject> UserAsync(string userName) =>
        Json.Objects(await session.GetArrayAsync($"/api/admin/users?search={Uri.EscapeDataString(userName)}"))
            .SingleOrDefault(u => (string?)u["userName"] == userName)
        ?? throw new Xunit.Sdk.XunitException($"Không tìm thấy tài khoản '{userName}'.");

    public async Task<string> UserIdAsync(string userName) => (string)(await UserAsync(userName))["id"]!;

    /// <summary>Tạo tài khoản, trả về id và mật khẩu tạm.</summary>
    public async Task<(string Id, string TemporaryPassword, JsonObject Body)> CreateUserAsync(
        string userName, string? departmentCode, params string[] roleNames)
    {
        var roleIds = new List<string>();
        foreach (var name in roleNames) roleIds.Add(await RoleIdAsync(name));
        using var response = await session.PostAsync("/api/admin/users",
            new { userName, fullName = $"Người thử {userName}", departmentCode, roleIds });
        await Expect.Status(response, HttpStatusCode.Created);
        var body = await Json.ReadObjectAsync(response);
        return ((string)body["user"]!["id"]!, (string)body["temporaryPassword"]!, body);
    }

    public async Task<JsonObject> CreateRoleAsync(string name, params string[] permissions)
    {
        using var response = await session.PostAsync("/api/admin/roles", new { name, description = "Vai trò tạo trong test", permissions });
        await Expect.Status(response, HttpStatusCode.Created);
        return await Json.ReadObjectAsync(response);
    }

    /// <summary>Sửa tài khoản, giữ nguyên các trường không truyền.</summary>
    public async Task<HttpResponseMessage> UpdateUserAsync(string userName, string? departmentCode = null, string[]? roleNames = null,
        bool keepDepartment = true)
    {
        var user = await UserAsync(userName);
        var roleIds = new List<string>();
        if (roleNames is null)
            roleIds.AddRange(Json.Objects(user["roles"]).Select(r => (string)r["id"]!));
        else
            foreach (var name in roleNames) roleIds.Add(await RoleIdAsync(name));
        var department = departmentCode ?? (keepDepartment ? (string?)user["department"]?["code"] : null);
        return await session.PutAsync($"/api/admin/users/{user["id"]}",
            new { fullName = (string?)user["fullName"], departmentCode = department, roleIds, concurrencyStamp = (string?)user["concurrencyStamp"] });
    }

    /// <summary>Sửa vai trò theo tên, gửi kèm concurrencyStamp vừa đọc (contract mục 6).</summary>
    public async Task<HttpResponseMessage> UpdateRoleAsync(string name, string? newName = null, string[]? permissions = null)
    {
        var role = await RoleAsync(name);
        return await session.PutAsync($"/api/admin/roles/{role["id"]}", new
        {
            name = newName ?? name,
            description = (string?)role["description"],
            permissions = permissions ?? Json.Strings(role["permissions"]).ToArray(),
            concurrencyStamp = (string?)role["concurrencyStamp"],
        });
    }

    public Task<JsonArray> GroupsAsync() => session.GetArrayAsync("/api/admin/groups");

    public async Task<JsonObject> GroupAsync(string name) =>
        Json.Objects(await GroupsAsync()).SingleOrDefault(g => (string?)g["name"] == name)
        ?? throw new Xunit.Sdk.XunitException($"Không có nhóm '{name}'.");

    /// <summary>Tạo nhóm (contract v1.16 mục 18.5). Id tài khoản tra bằng <paramref name="lookup"/> (mặc định chính phiên này).</summary>
    public async Task<HttpResponseMessage> CreateGroupAsync(string name, string[] roleNames, string[] userNames, AdminApi? lookup = null)
    {
        lookup ??= this;
        var roleIds = new List<string>();
        foreach (var role in roleNames) roleIds.Add(await lookup.RoleIdAsync(role));
        var userIds = new List<string>();
        foreach (var user in userNames) userIds.Add(await lookup.UserIdAsync(user));
        return await session.PostAsync("/api/admin/groups", new { name, description = "Nhóm tạo trong test", roleIds, userIds });
    }

    public async Task<JsonObject> CreateGroupOkAsync(string name, string[] roleNames, string[] userNames)
    {
        using var response = await CreateGroupAsync(name, roleNames, userNames);
        await Expect.Status(response, HttpStatusCode.Created);
        return await Json.ReadObjectAsync(response);
    }

    /// <summary>Sửa nhóm theo tên, giữ nguyên phần không truyền, gửi concurrencyStamp vừa đọc.</summary>
    public async Task<HttpResponseMessage> UpdateGroupAsync(string name, string[]? roleNames = null, string[]? userNames = null,
        AdminApi? lookup = null)
    {
        lookup ??= this;
        var group = await GroupAsync(name);
        var roleIds = new List<string>();
        if (roleNames is null) roleIds.AddRange(Json.Objects(group["roles"]).Select(r => (string)r["id"]!));
        else foreach (var role in roleNames) roleIds.Add(await lookup.RoleIdAsync(role));
        var userIds = new List<string>();
        if (userNames is null) userIds.AddRange(Json.Objects(group["members"]).Select(m => (string)m["id"]!));
        else foreach (var user in userNames) userIds.Add(await lookup.UserIdAsync(user));
        return await session.PutAsync($"/api/admin/groups/{group["id"]}", new
        {
            name, description = (string?)group["description"], roleIds, userIds, concurrencyStamp = (string?)group["concurrencyStamp"],
        });
    }

    /// <summary>Đăng nhập bằng mật khẩu tạm, đổi sang mật khẩu mới: tài khoản dùng được bình thường.</summary>
    public static async Task<(ApiSession Session, string Password)> ActivateAsync(DvpApiFactory factory, string userName, string temporaryPassword)
    {
        var user = new ApiSession(factory);
        await user.LoginAsync(userName, temporaryPassword);
        var password = Secrets.NewPassword();
        using var response = await user.PostAsync("/api/auth/change-password", new { currentPassword = temporaryPassword, newPassword = password });
        await Expect.Status(response, HttpStatusCode.NoContent);
        return (user, password);
    }
}
