using DvpDashboard.Api.Modules.Identity.Public;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Auth;

/// <summary>
/// Vai trò và quyền hiệu lực của 1 tài khoản (contract v1.16 mục 18.5, sửa mục 4.2): hợp của vai trò gán thẳng và vai trò của mọi nhóm
/// tài khoản đó thuộc. Nguồn duy nhất cho claims của cookie phiên (<see cref="AppClaimsPrincipalFactory"/>).
/// </summary>
/// <remarks>
/// Quyền admin:* chỉ lấy từ vai trò gán thẳng. Nhóm vốn không gắn được vai trò có admin:* (409 group_admin_role, role_in_group), nên
/// trong trạng thái hợp lệ bộ lọc này không đổi gì; nó chặn trường hợp DB bị sửa tay hoặc một luật 409 hỏng: khi đó thành viên nhóm vẫn
/// không có quyền quản trị. Các kiểm tra "giữ vai trò hệ thống", "đang giữ admin:*", last_admin (AdminProblems) cũng chỉ đọc vai trò gán thẳng.
/// </remarks>
public sealed record EffectiveAccess(IReadOnlyList<string> RoleNames, IReadOnlyList<string> Permissions)
{
    public static async Task<EffectiveAccess> LoadAsync(AuthDbContext db, string userId, CancellationToken ct = default)
    {
        var direct = await db.UserRoles.Where(ur => ur.UserId == userId).Select(ur => ur.RoleId).ToListAsync(ct);
        var viaGroups = await (from m in db.GroupMembers
                               join gr in db.GroupRoles on m.GroupId equals gr.GroupId
                               where m.UserId == userId
                               select gr.RoleId).Distinct().ToListAsync(ct);
        var roleIds = direct.Union(viaGroups, StringComparer.Ordinal).ToList();
        if (roleIds.Count == 0) return new EffectiveAccess([], []);

        var names = await db.Roles.Where(r => roleIds.Contains(r.Id)).Select(r => r.Name!).ToListAsync(ct);
        var claims = await db.RoleClaims
            .Where(c => roleIds.Contains(c.RoleId) && c.ClaimType == AppClaims.Permission)
            .Select(c => new { c.RoleId, c.ClaimValue })
            .ToListAsync(ct);
        var directIds = direct.ToHashSet(StringComparer.Ordinal);
        // Chỉ mã có trong danh mục, không trùng (quyền trùng giữa nhiều nhóm chỉ ghi 1 lần: cookie không phình theo số nhóm).
        var permissions = PermissionCatalog.Ordered(claims
            .Where(c => directIds.Contains(c.RoleId) || !(c.ClaimValue ?? "").StartsWith(Public.Permissions.AdminPrefix, StringComparison.Ordinal))
            .Select(c => c.ClaimValue));
        return new EffectiveAccess(names.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList(), permissions);
    }
}
