using System.Text.RegularExpressions;
using DvpDashboard.Api.Admin.Users;
using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using DvpDashboard.Api.Data;
using Mediator;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Admin;

/// <summary>
/// Quản lý tài khoản (contract mục 6). Không xoá cứng, chỉ khoá. Tên đăng nhập không đổi được sau khi tạo.
/// Endpoint chỉ bind input, gửi command/query (Admin/Users/), rồi đổi kết quả ra HTTP. Kiểm quyền theo endpoint
/// (RequirePermission, GuardPrivilegedTarget) ở filter; kiểm trong transaction và ghi nhật ký ở handler.
/// </summary>
internal static partial class UserAdmin
{
    internal const string Subject = "Tài khoản";

    [GeneratedRegex("^[a-z0-9._-]{3,32}$", RegexOptions.CultureInvariant)]
    internal static partial Regex UserNamePattern();

    internal sealed record Profile(string FullName, string? DepartmentCode, List<AppRole> Roles);

    public static void Map(RouteGroupBuilder admin)
    {
        admin.MapGet("/users", async (string? search, ISender sender) =>
                Results.Ok(await sender.Send(new ListUsersQuery(search))))
            .RequirePermission(Permissions.AdminUsers);
        admin.MapPost("/users", async (CreateUserRequest? body, AdminActor actor, ISender sender) =>
                (await sender.Send(new CreateUserCommand(body, actor))).ToResult(created => Results.Created((string?)null, created)))
            .RequirePermission(Permissions.AdminUsers);
        // Mọi thao tác lên 1 tài khoản cụ thể đi qua cùng nhóm: kiểm quyền admin:users, rồi kiểm đối tượng.
        // Endpoint thêm sau vào nhóm này tự có 2 lớp kiểm, không phải nhớ gắn.
        var account = admin.MapGroup("/users/{id}")
            .RequirePermission(Permissions.AdminUsers)
            .AddEndpointFilter(GuardPrivilegedTarget);
        account.MapPut("", async (string id, UpdateUserRequest? body, AdminActor actor, ISender sender) =>
            (await sender.Send(new UpdateUserCommand(id, body, actor))).ToResult(value => Results.Ok(value)));
        account.MapPost("/reset-password", async (string id, AdminActor actor, ISender sender) =>
            (await sender.Send(new ResetPasswordCommand(id, actor))).ToResult(value => Results.Ok(value)));
        account.MapPost("/disable", async (string id, AdminActor actor, ISender sender, CancellationToken ct) =>
            (await sender.Send(new DisableUserCommand(id, actor), ct)).ToResult(_ => Results.NoContent()));
        account.MapPost("/enable", async (string id, AdminActor actor, ISender sender) =>
            (await sender.Send(new EnableUserCommand(id, actor))).ToResult(_ => Results.NoContent()));
    }

    /// <summary>
    /// Tài khoản đang giữ bất kỳ quyền admin:* nào chỉ được người giữ vai trò hệ thống thao tác (sửa, đổi vai trò, khoá,
    /// mở khoá, đặt lại mật khẩu). Nếu không, người chỉ có admin:users đặt lại mật khẩu admin rồi đăng nhập bằng mật khẩu tạm
    /// là chiếm được quyền hệ thống. Trạng thái đọc từ DB, không tin claim trong cookie.
    /// </summary>
    private static async ValueTask<object?> GuardPrivilegedTarget(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        var http = ctx.HttpContext;
        var targetId = http.GetRouteValue("id") as string ?? "";
        var services = http.RequestServices;
        var db = services.GetRequiredService<AuthDbContext>();
        var users = services.GetRequiredService<UserManager<AppUser>>();
        if (await AdminProblems.UserHasAdminPermissionAsync(db, targetId)
            && !await AdminProblems.HoldsSystemRoleAsync(db, users.GetUserId(http.User) ?? ""))
            return AdminProblems.PrivilegedTargetNeedsSystem().ToResult();
        return await next(ctx);
    }

    internal static async Task<Profile> ValidateProfileAsync(string? fullName, string? departmentCode, IReadOnlyList<string?>? roleIds,
        AuthDbContext db, DepartmentCatalog data, Dictionary<string, string[]> errors)
    {
        var name = (fullName ?? "").Trim();
        if (name.Length is < 1 or > 100) errors["fullName"] = ["Họ tên dài 1–100 ký tự."];

        var department = string.IsNullOrWhiteSpace(departmentCode) ? null : departmentCode.Trim();
        if (department is not null && data.Departments.All(d => d.Code != department))
            errors["departmentCode"] = ["Phòng ban không tồn tại."];

        var ids = (roleIds ?? []).Where(r => !string.IsNullOrWhiteSpace(r)).Select(r => r!).Distinct().ToList();
        var roles = ids.Count == 0 ? [] : await db.Roles.Where(r => ids.Contains(r.Id)).ToListAsync();
        if (roleIds is null || roleIds.Count == 0)
            errors["roleIds"] = ["Chọn ít nhất 1 vai trò."];
        else if (ids.Count != roleIds.Distinct().Count() || roles.Count != ids.Count)
            errors["roleIds"] = ["Có vai trò không tồn tại."];

        if (department is null && roles.Count > 0 && !errors.ContainsKey("departmentCode"))
        {
            var ownRoleIds = await db.RoleClaims
                .Where(c => ids.Contains(c.RoleId) && c.ClaimType == AppClaims.Permission && c.ClaimValue == Permissions.WorkforceOwn)
                .Select(c => c.RoleId)
                .ToListAsync();
            if (ownRoleIds.Count > 0)
                errors["departmentCode"] =
                    [$"Vai trò {RoleList(roles.Where(r => ownRoleIds.Contains(r.Id)).Select(r => r.Name))} chỉ xem lương phòng mình, cần chọn phòng ban."];
        }

        return new Profile(name, department, roles);
    }

    internal static async Task<Dictionary<string, List<RoleRefDto>>> RolesByUserAsync(AuthDbContext db, string? userId = null)
    {
        var query = from ur in db.UserRoles
                    join r in db.Roles on ur.RoleId equals r.Id
                    select new { ur.UserId, r.Id, r.Name };
        if (userId is not null) query = query.Where(x => x.UserId == userId);
        var rows = await query.ToListAsync();
        return rows.GroupBy(x => x.UserId).ToDictionary(
            g => g.Key,
            g => g.Select(x => new RoleRefDto(x.Id, x.Name ?? "")).OrderBy(r => r.Name, StringComparer.Ordinal).ToList());
    }

    internal static UserSummaryDto Summary(AppUser u, Dictionary<string, List<RoleRefDto>> roles, DepartmentCatalog data) =>
        new(u.Id, u.UserName ?? "", u.FullName, AuthEndpoints.DepartmentOf(u.DepartmentCode, data),
            roles.GetValueOrDefault(u.Id) ?? [],
            u.IsDisabled ? "disabled" : u.LockoutEnd > DateTimeOffset.UtcNow ? "locked" : "active",
            u.MustChangePassword,
            IsoTime.Utc(u.LastLoginAt),
            u.ConcurrencyStamp ?? "");

    /// <summary>Tên hiện tại của các vai trò đã chọn, đọc lại trong transaction; null nếu có vai trò vừa bị xoá.</summary>
    internal static async Task<List<string>?> FreshRolesAsync(AuthDbContext db, List<AppRole> chosen)
    {
        var ids = chosen.Select(r => r.Id).ToList();
        var names = await db.Roles.AsNoTracking().Where(r => ids.Contains(r.Id)).Select(r => r.Name!).ToListAsync();
        return names.Count == ids.Count ? names : null;
    }

    internal static ApiError RoleGone() =>
        ApiError.Validation("roleIds", "Có vai trò vừa bị xoá hoặc đổi tên. Tải lại danh sách vai trò rồi thử lại.");

    internal static ApiError Stale() =>
        ApiError.Conflict("concurrency_conflict", "Tài khoản vừa được người khác sửa. Tải lại rồi thử lại.");

    internal static string RoleList(IEnumerable<string?> names) => "[" + string.Join(", ", names.Order(StringComparer.Ordinal)) + "]";

    internal static ApiError UserNotFound() => ApiError.NotFound("Không tìm thấy tài khoản.");

    internal static ApiError UserNameTaken(string userName) =>
        ApiError.Conflict("username_taken", $"Tên đăng nhập '{userName}' đã có người dùng.");
}
