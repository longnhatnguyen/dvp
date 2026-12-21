using System.Text.RegularExpressions;
using DvpDashboard.Api.Modules.Identity.Admin.Users;
using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Admin;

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

    internal sealed record Profile(string FullName, string? DepartmentCode, string? PositionCode, List<AppRole> Roles);

    /// <summary>
    /// Chức vụ gửi lên (v1.16 mục 18.4). <paramref name="Keep"/>: PUT không gửi trường này thì giữ nguyên chức vụ hiện tại.
    /// <paramref name="Invalid"/>: gửi sai kiểu (không phải chuỗi hay null).
    /// </summary>
    internal readonly record struct PositionChoice(bool Keep, string? Code, bool Invalid = false)
    {
        public static PositionChoice Of(string? code) => new(false, code);

        public static PositionChoice Of(System.Text.Json.JsonElement raw) => raw.ValueKind switch
        {
            System.Text.Json.JsonValueKind.Undefined => new(true, null),
            System.Text.Json.JsonValueKind.Null => new(false, null),
            System.Text.Json.JsonValueKind.String => new(false, raw.GetString()),
            _ => new(false, null, Invalid: true),
        };
    }

    public static void Map(RouteGroupBuilder admin)
    {
        admin.MapGet("/users", async (string? search, string? department, string? position, ISender sender) =>
                Results.Ok(await sender.Send(new ListUsersQuery(search, department, position))))
            // v1.16: admin:groups chỉ được đọc danh sách để chọn thành viên nhóm; ghi vẫn cần admin:users.
            .RequirePermission(Permissions.AdminUsers, Permissions.AdminGroups);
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

    /// <summary>
    /// Kiểm họ tên, phòng, chức vụ, vai trò. <paramref name="existing"/>: tài khoản đang sửa (null khi tạo). Phòng ban và chức vụ (v1.16 mục
    /// 18.3, 18.4): tạo mới chỉ chọn được mục đang dùng; khi sửa được giữ mục hiện tại dù đã ngừng dùng, đổi sang mục khác thì mục đó phải đang dùng.
    /// </summary>
    internal static async Task<Profile> ValidateProfileAsync(string? fullName, string? departmentCode, IReadOnlyList<string?>? roleIds,
        PositionChoice positionChoice, AppUser? existing, AuthDbContext db, DepartmentCatalog data, Dictionary<string, string[]> errors)
    {
        var name = (fullName ?? "").Trim();
        if (name.Length is < 1 or > 100) errors["fullName"] = ["Họ tên dài 1–100 ký tự."];

        var department = string.IsNullOrWhiteSpace(departmentCode) ? null : departmentCode.Trim();
        var found = department is null ? null : data.Find(department);
        if (department is not null && found is null)
            errors["departmentCode"] = ["Phòng ban không tồn tại."];
        else if (found is { Active: false } && department != existing?.DepartmentCode)
            errors["departmentCode"] = ["Phòng ban đã ngừng dùng. Chọn phòng ban khác."];

        var position = positionChoice.Keep ? existing?.PositionCode
            : string.IsNullOrWhiteSpace(positionChoice.Code) ? null : positionChoice.Code.Trim().ToUpperInvariant();
        if (positionChoice.Invalid)
            errors["positionCode"] = ["Chức vụ phải là mã chức vụ hoặc null."];
        else if (!positionChoice.Keep && position is not null)
        {
            var stored = await db.Positions.AsNoTracking().Where(p => p.Code == position).Select(p => new { p.Code, p.Active }).FirstOrDefaultAsync();
            if (stored is null) errors["positionCode"] = ["Chức vụ không tồn tại."];
            else if (!stored.Active && stored.Code != existing?.PositionCode) errors["positionCode"] = ["Chức vụ đã ngừng dùng. Chọn chức vụ khác."];
            else position = stored.Code;
        }

        var ids = (roleIds ?? []).Where(r => !string.IsNullOrWhiteSpace(r)).Select(r => r!).Distinct().ToList();
        var roles = ids.Count == 0 ? [] : await db.Roles.Where(r => ids.Contains(r.Id)).ToListAsync();
        if (roleIds is null || roleIds.Count == 0)
            errors["roleIds"] = ["Chọn ít nhất 1 vai trò."];
        else if (ids.Count != roleIds.Distinct().Count() || roles.Count != ids.Count)
            errors["roleIds"] = ["Có vai trò không tồn tại."];

        if (department is null && roles.Count > 0 && !errors.ContainsKey("departmentCode"))
        {
            var ownRoleIds = await db.RoleClaims
                .Where(c => ids.Contains(c.RoleId) && c.ClaimType == AppClaims.Permission && c.ClaimValue == Permissions.HrScopeOwn)
                .Select(c => c.RoleId)
                .ToListAsync();
            if (ownRoleIds.Count > 0)
                errors["departmentCode"] =
                    [$"Vai trò {RoleList(roles.Where(r => ownRoleIds.Contains(r.Id)).Select(r => r.Name))} chỉ xem lương phòng mình, cần chọn phòng ban."];
        }

        return new Profile(name, department, position, roles);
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

    /// <summary>Nhóm của từng tài khoản (chỉ đọc ở form tài khoản, v1.16), theo tên.</summary>
    internal static async Task<Dictionary<string, List<GroupRefDto>>> GroupsByUserAsync(AuthDbContext db, string? userId = null)
    {
        var query = from m in db.GroupMembers
                    join g in db.Groups on m.GroupId equals g.Id
                    select new { m.UserId, g.Id, g.Name };
        if (userId is not null) query = query.Where(x => x.UserId == userId);
        var rows = await query.ToListAsync();
        return rows.GroupBy(x => x.UserId).ToDictionary(
            g => g.Key,
            g => g.Select(x => new GroupRefDto(x.Id, x.Name)).OrderBy(x => x.Name, StringComparer.Ordinal).ToList());
    }

    /// <summary>Tên chức vụ theo mã (cả chức vụ đã ngừng dùng).</summary>
    internal static Task<Dictionary<string, string>> PositionNamesAsync(AuthDbContext db) =>
        db.Positions.AsNoTracking().ToDictionaryAsync(p => p.Code, p => p.Name);

    /// <summary>Tóm tắt 1 tài khoản để trả về sau khi tạo/sửa: đọc vai trò, nhóm, chức vụ của riêng tài khoản đó.</summary>
    internal static async Task<UserSummaryDto> SummaryAsync(AuthDbContext db, AppUser u, DepartmentCatalog data) =>
        Summary(u, await RolesByUserAsync(db, u.Id), await GroupsByUserAsync(db, u.Id), await PositionNamesAsync(db), data);

    internal static UserSummaryDto Summary(AppUser u, Dictionary<string, List<RoleRefDto>> roles, Dictionary<string, List<GroupRefDto>> groups,
        Dictionary<string, string> positions, DepartmentCatalog data) =>
        new(u.Id, u.UserName ?? "", u.FullName, AuthEndpoints.DepartmentOf(u.DepartmentCode, data),
            roles.GetValueOrDefault(u.Id) ?? [],
            StatusOf(u.IsDisabled, u.LockoutEnd),
            u.MustChangePassword,
            IsoTime.Utc(u.LastLoginAt),
            u.ConcurrencyStamp ?? "",
            u.PositionCode is { } code ? new PositionRefDto(code, positions.GetValueOrDefault(code) ?? code) : null,
            groups.GetValueOrDefault(u.Id) ?? []);

    /// <summary>Trạng thái tài khoản (contract mục 6): disabled (admin khoá) | locked (khoá tạm vì nhập sai) | active.</summary>
    internal static string StatusOf(bool isDisabled, DateTimeOffset? lockoutEnd) =>
        isDisabled ? "disabled" : lockoutEnd > DateTimeOffset.UtcNow ? "locked" : "active";

    /// <summary>Tên hiện tại của các vai trò đã chọn, đọc lại trong transaction; null nếu có vai trò vừa bị xoá.</summary>
    internal static async Task<List<string>?> FreshRolesAsync(AuthDbContext db, List<AppRole> chosen)
    {
        var ids = chosen.Select(r => r.Id).ToList();
        var names = await db.Roles.AsNoTracking().Where(r => ids.Contains(r.Id)).Select(r => r.Name!).ToListAsync();
        return names.Count == ids.Count ? names : null;
    }

    /// <summary>
    /// Kiểm lại chức vụ mới chọn trong khoá quản trị (VAN_DIJK M1): sửa/ngừng dùng chức vụ cũng đi qua <see cref="AdminWriteLock"/>, nên đọc ở đây
    /// thấy trạng thái mới nhất. Giữ nguyên chức vụ hiện tại thì không kiểm (được giữ cả khi đã ngừng dùng).
    /// Phòng ban không kiểm lại ở đây: danh mục ở DB port, khoá riêng (DepartmentWrites.Gate); nếu chen ngang thì kết quả là tài khoản thuộc
    /// phòng vừa ngừng dùng, đúng trạng thái contract 18.3 vẫn cho phép, nên không đáng thêm một tầng khoá chéo.
    /// </summary>
    internal static async Task<ApiError?> PositionUnavailableAsync(AuthDbContext db, string? position, string? current)
    {
        if (position is null || position == current) return null;
        var active = await db.Positions.AsNoTracking().Where(p => p.Code == position).Select(p => (bool?)p.Active).FirstOrDefaultAsync();
        return active switch
        {
            true => null,
            null => ApiError.Validation("positionCode", "Chức vụ không tồn tại."),
            false => ApiError.Validation("positionCode", "Chức vụ vừa ngừng dùng. Chọn chức vụ khác."),
        };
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
