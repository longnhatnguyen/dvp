using DvpDashboard.Api.Admin.Roles;
using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using Mediator;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Admin;

/// <summary>
/// Quản lý vai trò (contract mục 6). Đổi quyền của vai trò không huỷ phiên; quyền mới có hiệu lực trong ≤ 1 phút
/// vì claims được đọc lại từ DB mỗi lần kiểm security stamp.
/// Endpoint chỉ bind input, gửi command/query (Admin/Roles/), rồi đổi kết quả ra HTTP.
/// </summary>
internal static class RoleAdmin
{
    internal const string Subject = "Vai trò";

    internal sealed record RoleInput(string Name, string Description, List<string> Permissions);

    public static void Map(RouteGroupBuilder admin)
    {
        admin.MapGet("/roles", async (ISender sender) => Results.Ok(await sender.Send(new ListRolesQuery())))
            .RequirePermission(Permissions.AdminUsers, Permissions.AdminRoles);
        admin.MapPost("/roles", async (RoleRequest? body, AdminActor actor, ISender sender) =>
                (await sender.Send(new CreateRoleCommand(body, actor))).ToResult(created => Results.Created((string?)null, created)))
            .RequirePermission(Permissions.AdminRoles);
        admin.MapPut("/roles/{id}", async (string id, RoleRequest? body, AdminActor actor, ISender sender) =>
                (await sender.Send(new UpdateRoleCommand(id, body, actor))).ToResult(value => Results.Ok(value)))
            .RequirePermission(Permissions.AdminRoles);
        admin.MapDelete("/roles/{id}", async (string id, AdminActor actor, ISender sender) =>
                (await sender.Send(new DeleteRoleCommand(id, actor))).ToResult(_ => Results.NoContent()))
            .RequirePermission(Permissions.AdminRoles);
    }

    internal static RoleInput? Validate(RoleRequest? body) => Errors(body).Count == 0
        ? new RoleInput(body!.Name!.Trim(), (body.Description ?? "").Trim(), Normalize(body.Permissions))
        : null;

    internal static ApiError ValidationOf(RoleRequest? body) => ApiError.Validation(Errors(body));

    internal static Dictionary<string, string[]> Errors(RoleRequest? body, bool requireStamp = false)
    {
        var errors = new Dictionary<string, string[]>();
        if (requireStamp && string.IsNullOrWhiteSpace(body?.ConcurrencyStamp))
            errors["concurrencyStamp"] = ["Thiếu concurrencyStamp. Tải lại vai trò rồi thử lại."];
        var name = (body?.Name ?? "").Trim();
        if (name.Length is < 2 or > 64) errors["name"] = ["Tên vai trò dài 2–64 ký tự."];
        if ((body?.Description ?? "").Trim().Length > 200) errors["description"] = ["Mô tả tối đa 200 ký tự."];

        var raw = body?.Permissions ?? [];
        var permissionErrors = new List<string>();
        var unknown = raw.Where(p => p is null || !Permissions.Exists(p)).Select(p => p ?? "null").Distinct().ToList();
        if (unknown.Count > 0) permissionErrors.Add($"Quyền không có trong danh mục: {string.Join(", ", unknown)}.");
        if (raw.Contains(Permissions.WorkforceAll) && raw.Contains(Permissions.WorkforceOwn))
            permissionErrors.Add("Không chọn cùng lúc 'Tất cả phòng ban' và 'Chỉ phòng mình'.");
        if (permissionErrors.Count > 0) errors["permissions"] = permissionErrors.ToArray();
        return errors;
    }

    /// <summary>Bỏ trùng, xếp theo thứ tự danh mục quyền.</summary>
    internal static List<string> Normalize(IReadOnlyList<string?>? permissions)
    {
        var set = (permissions ?? []).Where(p => p is not null).ToHashSet(StringComparer.Ordinal);
        return Permissions.All.Select(p => p.Code).Where(set.Contains).ToList();
    }

    internal static async Task<Dictionary<string, List<string>>> PermissionsByRoleAsync(AuthDbContext db)
    {
        var rows = await db.RoleClaims.Where(c => c.ClaimType == AppClaims.Permission).Select(c => new { c.RoleId, c.ClaimValue }).ToListAsync();
        return rows.GroupBy(r => r.RoleId).ToDictionary(g => g.Key, g => Normalize(g.Select(r => r.ClaimValue).ToList()));
    }

    internal static bool IsAdminPermission(string permission) => permission.StartsWith("admin:", StringComparison.Ordinal);

    internal static IdentityRoleClaim<string> NewClaim(string roleId, string permission) =>
        new() { RoleId = roleId, ClaimType = AppClaims.Permission, ClaimValue = permission };

    internal static RoleDto ToDto(AppRole role, IReadOnlyList<string> permissions, int userCount) =>
        new(role.Id, role.Name ?? "", role.Description, permissions, userCount, role.IsSystem, role.ConcurrencyStamp ?? "");

    internal static ApiError Stale() => ApiError.Conflict("concurrency_conflict", "Vai trò vừa được người khác sửa. Tải lại rồi thử lại.");

    internal static string PermissionList(IEnumerable<string> permissions) => "[" + string.Join(", ", permissions) + "]";

    internal static ApiError RoleNotFound() => ApiError.NotFound("Không tìm thấy vai trò.");

    internal static ApiError NameTaken(string name) => ApiError.Conflict("role_name_taken", $"Đã có vai trò tên '{name}'.");
}
