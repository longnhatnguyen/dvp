using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Contracts;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Admin.Roles;

/// <summary>Danh sách vai trò: vai trò hệ thống trước, rồi theo tên; kèm quyền, số tài khoản đang giữ (gán thẳng) và số nhóm đang gắn.</summary>
public sealed record ListRolesQuery : IQuery<List<RoleDto>>;

public sealed class ListRolesHandler(AuthDbContext db) : IQueryHandler<ListRolesQuery, List<RoleDto>>
{
    public async ValueTask<List<RoleDto>> Handle(ListRolesQuery query, CancellationToken cancellationToken)
    {
        var roles = await db.Roles.AsNoTracking().ToListAsync();
        var permissions = await RoleAdmin.PermissionsByRoleAsync(db);
        var userCounts = await db.UserRoles.GroupBy(ur => ur.RoleId).Select(g => new { RoleId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RoleId, x => x.Count);
        var groupCounts = await db.GroupRoles.GroupBy(gr => gr.RoleId).Select(g => new { RoleId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RoleId, x => x.Count);
        return roles
            .OrderByDescending(r => r.IsSystem).ThenBy(r => r.Name, StringComparer.Ordinal)
            .Select(r => RoleAdmin.ToDto(r, permissions.GetValueOrDefault(r.Id) ?? [], userCounts.GetValueOrDefault(r.Id), groupCounts.GetValueOrDefault(r.Id)))
            .ToList();
    }
}
