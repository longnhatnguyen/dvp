using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using DvpDashboard.Api.Data;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Admin.Users;

/// <summary>Danh sách tài khoản, lọc theo tên đăng nhập hoặc họ tên.</summary>
public sealed record ListUsersQuery(string? Search) : IQuery<List<UserSummaryDto>>;

public sealed class ListUsersHandler(AuthDbContext db, DepartmentCatalog data) : IQueryHandler<ListUsersQuery, List<UserSummaryDto>>
{
    public async ValueTask<List<UserSummaryDto>> Handle(ListUsersQuery query, CancellationToken cancellationToken)
    {
        var users = await db.Users.AsNoTracking().OrderBy(u => u.UserName).ToListAsync();
        // Lọc trong bộ nhớ: so khớp không phân biệt hoa thường của DB phụ thuộc collation, còn họ tên có dấu.
        if (query.Search?.Trim() is { Length: > 0 } term)
            users = users.Where(u => (u.UserName ?? "").Contains(term, StringComparison.OrdinalIgnoreCase)
                || u.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        var roles = await UserAdmin.RolesByUserAsync(db);
        return users.Select(u => UserAdmin.Summary(u, roles, data)).ToList();
    }
}
