using DvpDashboard.Api.Modules.Identity.Admin.Roles;
using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Admin;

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
            // v1.16: admin:groups chỉ được đọc để chọn vai trò cho nhóm; ghi vẫn cần admin:roles.
            .RequirePermission(Permissions.AdminUsers, Permissions.AdminRoles, Permissions.AdminGroups);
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

        var permissionErrors = PermissionErrors(body?.Permissions ?? []);
        if (permissionErrors.Count > 0) errors["permissions"] = permissionErrors.ToArray();
        return errors;
    }

    /// <summary>
    /// Luật quyền của vai trò (contract v1.9 mục 6), mỗi luật 1 câu liệt kê mã vi phạm. So khớp đúng ký tự: " x", "X" là mã lạ.
    /// Không có wildcard: tick cả module trên giao diện được gửi lên thành các mã lá.
    /// </summary>
    internal static List<string> PermissionErrors(IReadOnlyList<string?> raw)
    {
        var errors = new List<string>();
        var unknown = raw.Where(p => p is null || !PermissionCatalog.Exists(p)).Select(p => p ?? "null").Distinct().ToList();
        if (unknown.Count > 0) errors.Add($"Quyền không có trong danh mục: {string.Join(", ", unknown)}.");

        var codes = PermissionCatalog.Ordered(raw);
        var set = codes.ToHashSet(StringComparer.Ordinal);
        var exportWithoutView = PermissionCatalog.Screens.SelectMany(s => s.Reports)
            .Where(r => r.ExportCode is { } export && set.Contains(export) && !set.Contains(r.ViewCode))
            .Select(r => r.ExportCode!)
            .ToList();
        if (exportWithoutView.Count > 0)
            errors.Add($"Quyền xuất Excel cần quyền xem cùng báo cáo: {string.Join(", ", exportWithoutView)}.");

        var hasAll = set.Contains(Permissions.HrScopeAll);
        var hasOwn = set.Contains(Permissions.HrScopeOwn);
        if (hasAll && hasOwn)
            errors.Add("Không chọn cùng lúc 'Tất cả phòng ban' và 'Chỉ phòng mình'.");
        // Phạm vi tính theo tài khoản (hợp các vai trò), nhưng vai trò mang báo cáo Nhân sự vẫn phải tự nói rõ phạm vi của nó.
        if (!hasAll && !hasOwn && PermissionCatalog.LeavesOf("hr.").Any(set.Contains))
            errors.Add("Quyền Nhân sự cần chọn phạm vi: tất cả phòng ban hoặc chỉ phòng mình.");
        return errors;
    }

    /// <summary>Bỏ trùng và mã ngoài danh mục, xếp theo thứ tự danh mục quyền.</summary>
    internal static List<string> Normalize(IReadOnlyList<string?>? permissions) => PermissionCatalog.Ordered(permissions ?? []);

    internal static async Task<Dictionary<string, List<string>>> PermissionsByRoleAsync(AuthDbContext db)
    {
        var rows = await db.RoleClaims.Where(c => c.ClaimType == AppClaims.Permission).Select(c => new { c.RoleId, c.ClaimValue }).ToListAsync();
        return rows.GroupBy(r => r.RoleId).ToDictionary(g => g.Key, g => Normalize(g.Select(r => r.ClaimValue).ToList()));
    }

    internal static bool IsAdminPermission(string permission) => permission.StartsWith(Permissions.AdminPrefix, StringComparison.Ordinal);

    internal static IdentityRoleClaim<string> NewClaim(string roleId, string permission) =>
        new() { RoleId = roleId, ClaimType = AppClaims.Permission, ClaimValue = permission };

    internal static RoleDto ToDto(AppRole role, IReadOnlyList<string> permissions, int userCount, int groupCount) =>
        new(role.Id, role.Name ?? "", role.Description, permissions, userCount, role.IsSystem, role.ConcurrencyStamp ?? "", groupCount);

    internal static ApiError Stale() => ApiError.Conflict("concurrency_conflict", "Vai trò vừa được người khác sửa. Tải lại rồi thử lại.");

    internal static string PermissionList(IEnumerable<string> permissions) => "[" + string.Join(", ", permissions) + "]";

    internal static ApiError RoleNotFound() => ApiError.NotFound("Không tìm thấy vai trò.");

    internal static ApiError NameTaken(string name) => ApiError.Conflict("role_name_taken", $"Đã có vai trò tên '{name}'.");
}
