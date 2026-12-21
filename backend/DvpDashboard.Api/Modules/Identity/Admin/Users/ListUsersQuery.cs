using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Ingestion.Public;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Admin.Users;

/// <summary>Danh sách tài khoản, lọc theo tên đăng nhập hoặc họ tên; (v1.16) theo mã phòng, mã chức vụ (khớp đúng).</summary>
public sealed record ListUsersQuery(string? Search, string? Department = null, string? Position = null) : IQuery<List<UserSummaryDto>>;

public sealed class ListUsersHandler(AuthDbContext db, DepartmentCatalog data) : IQueryHandler<ListUsersQuery, List<UserSummaryDto>>
{
    public async ValueTask<List<UserSummaryDto>> Handle(ListUsersQuery query, CancellationToken cancellationToken)
    {
        var users = await db.Users.AsNoTracking().OrderBy(u => u.UserName).ToListAsync();
        // Lọc trong bộ nhớ: so khớp không phân biệt hoa thường của DB phụ thuộc collation, còn họ tên có dấu.
        if (query.Search?.Trim() is { Length: > 0 } term)
            users = users.Where(u => (u.UserName ?? "").Contains(term, StringComparison.OrdinalIgnoreCase)
                || u.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        if (query.Department?.Trim() is { Length: > 0 } department)
            users = users.Where(u => u.DepartmentCode == department).ToList();
        if (query.Position?.Trim() is { Length: > 0 } position)
            users = users.Where(u => u.PositionCode == position).ToList();
        var roles = await UserAdmin.RolesByUserAsync(db);
        var groups = await UserAdmin.GroupsByUserAsync(db);
        var positions = await UserAdmin.PositionNamesAsync(db);
        return users.Select(u => UserAdmin.Summary(u, roles, groups, positions, data)).ToList();
    }
}
