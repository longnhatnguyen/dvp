using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Admin.Roles;

/// <summary>Danh sách vai trò: vai trò hệ thống trước, rồi theo tên; kèm quyền và số tài khoản đang giữ.</summary>
public sealed record ListRolesQuery : IQuery<List<RoleDto>>;

public sealed class ListRolesHandler(AuthDbContext db) : IQueryHandler<ListRolesQuery, List<RoleDto>>
{
    public async ValueTask<List<RoleDto>> Handle(ListRolesQuery query, CancellationToken cancellationToken)
    {
        var roles = await db.Roles.AsNoTracking().ToListAsync();
        var permissions = await RoleAdmin.PermissionsByRoleAsync(db);
        var userCounts = await db.UserRoles.GroupBy(ur => ur.RoleId).Select(g => new { RoleId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RoleId, x => x.Count);
        return roles
            .OrderByDescending(r => r.IsSystem).ThenBy(r => r.Name, StringComparer.Ordinal)
            .Select(r => RoleAdmin.ToDto(r, permissions.GetValueOrDefault(r.Id) ?? [], userCounts.GetValueOrDefault(r.Id)))
            .ToList();
    }
}
