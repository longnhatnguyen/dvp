using System.Data;
using System.Text.RegularExpressions;
using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using DvpDashboard.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Admin;

/// <summary>Quản lý tài khoản (contract mục 6). Không xoá cứng, chỉ khoá. Tên đăng nhập không đổi được sau khi tạo.</summary>
internal static partial class UserAdmin
{
    private const string Subject = "Tài khoản";

    [GeneratedRegex("^[a-z0-9._-]{3,32}$", RegexOptions.CultureInvariant)]
    private static partial Regex UserNamePattern();

    private sealed record Profile(string FullName, string? DepartmentCode, List<AppRole> Roles);

    public static void Map(RouteGroupBuilder admin)
    {
        admin.MapGet("/users", List).RequirePermission(Permissions.AdminUsers);
        admin.MapPost("/users", Create).RequirePermission(Permissions.AdminUsers);
        // Mọi thao tác lên 1 tài khoản cụ thể đi qua cùng nhóm: kiểm quyền admin:users, rồi kiểm đối tượng.
        // Endpoint thêm sau vào nhóm này tự có 2 lớp kiểm, không phải nhớ gắn.
        var account = admin.MapGroup("/users/{id}")
            .RequirePermission(Permissions.AdminUsers)
            .AddEndpointFilter(GuardPrivilegedTarget);
        account.MapPut("", Update);
        account.MapPost("/reset-password", ResetPassword);
        account.MapPost("/disable", Disable);
        account.MapPost("/enable", Enable);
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
            return AdminProblems.PrivilegedTargetNeedsSystem();
        return await next(ctx);
    }

    private static async Task<IResult> List(string? search, AuthDbContext db, IPortDataSource data)
    {
        var users = await db.Users.AsNoTracking().OrderBy(u => u.UserName).ToListAsync();
        // Lọc trong bộ nhớ: SQLite chỉ so không phân biệt hoa thường với chữ ASCII, còn họ tên có dấu.
        if (search?.Trim() is { Length: > 0 } term)
            users = users.Where(u => (u.UserName ?? "").Contains(term, StringComparison.OrdinalIgnoreCase)
                || u.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        var roles = await RolesByUserAsync(db);
        return Results.Ok(users.Select(u => Summary(u, roles, data)).ToList());
    }

    private static async Task<IResult> Create(CreateUserRequest? body, HttpContext http, UserManager<AppUser> users,
        AuthDbContext db, IPortDataSource data, AuditLog audit)
    {
        var errors = new Dictionary<string, string[]>();
        var userName = (body?.UserName ?? "").Trim().ToLowerInvariant();
        if (!UserNamePattern().IsMatch(userName))
            errors["userName"] = ["Tên đăng nhập dài 3–32 ký tự, chỉ gồm chữ thường không dấu, chữ số và các ký tự . _ -"];
        var profile = await ValidateProfileAsync(body?.FullName, body?.DepartmentCode, body?.RoleIds, db, data, errors);
        if (errors.Count > 0) return ApiProblem.Validation(errors);
        if (await users.FindByNameAsync(userName) is not null) return UserNameTaken(userName);

        var user = new AppUser { UserName = userName, FullName = profile.FullName, DepartmentCode = profile.DepartmentCode, MustChangePassword = true };
        var temporaryPassword = PasswordGenerator.Generate();
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            // Đọc lại vai trò trong transaction: vai trò có thể vừa bị xoá hoặc đổi tên sau bước validate.
            if (await FreshRolesAsync(db, profile.Roles) is not { } roleNames) return RoleGone();
            var actorIsSystem = await AdminProblems.HoldsSystemRoleAsync(db, users.GetUserId(http.User) ?? "");
            if (!actorIsSystem && await AdminProblems.AnyRoleHasAdminPermissionAsync(db, roleNames))
                return AdminProblems.AdminRoleNeedsSystem();
            user.PasswordIssuedByNonSystemAdmin = !actorIsSystem;
            IdentityResult result;
            try
            {
                result = await users.CreateAsync(user, temporaryPassword);
            }
            catch (DbUpdateException)
            {
                // Hai admin tạo cùng tên cùng lúc: chỉ mục unique của tên đăng nhập chặn người đến sau.
                return UserNameTaken(userName);
            }
            if (result.Succeeded)
            {
                try
                {
                    result = await users.AddToRolesAsync(user, roleNames);
                }
                catch (InvalidOperationException)
                {
                    return RoleGone();
                }
            }
            if (!result.Succeeded) return AdminProblems.FromIdentity(result, Subject);
            await tx.CommitAsync();
        }

        await audit.WriteAsync(http, "user.create", AuditLog.Actor(http),
            $"Tạo tài khoản {userName}: {profile.FullName}; phòng {profile.DepartmentCode ?? "—"}; vai trò {RoleList(profile.Roles.Select(r => r.Name))}.");
        var summary = Summary(user, await RolesByUserAsync(db, user.Id), data);
        return Results.Created((string?)null, new CreateUserResultDto(summary, temporaryPassword));
    }

    /// <summary>
    /// Sửa họ tên, phòng, vai trò. Không huỷ phiên: quyền mới có hiệu lực trong ≤ 1 phút (security stamp giữ nguyên).
    /// concurrencyStamp bắt buộc: form mở trước khi người khác sửa thì không được lưu đè (409).
    /// </summary>
    private static async Task<IResult> Update(string id, UpdateUserRequest? body, HttpContext http, UserManager<AppUser> users,
        AuthDbContext db, IPortDataSource data, AuditLog audit)
    {
        var user = await users.FindByIdAsync(id);
        if (user is null) return UserNotFound();
        var errors = new Dictionary<string, string[]>();
        var profile = await ValidateProfileAsync(body?.FullName, body?.DepartmentCode, body?.RoleIds, db, data, errors);
        if (string.IsNullOrWhiteSpace(body?.ConcurrencyStamp)) errors["concurrencyStamp"] = ["Thiếu concurrencyStamp. Tải lại tài khoản rồi thử lại."];
        if (errors.Count > 0) return ApiProblem.Validation(errors);
        if (body!.ConcurrencyStamp != user.ConcurrencyStamp) return Stale();

        var before = (user.FullName, user.DepartmentCode);
        IList<string> currentRoles;
        List<string> newRoles;
        // Serializable (SQLite: BEGIN IMMEDIATE) để 2 thao tác đồng thời không cùng vượt qua kiểm tra admin cuối cùng.
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable))
        {
            // Đọc lại vai trò trong transaction: vai trò có thể vừa bị xoá hoặc đổi tên sau bước validate.
            if (await FreshRolesAsync(db, profile.Roles) is not { } fresh) return RoleGone();
            newRoles = fresh;
            var addsSystemRole = await db.Roles.AsNoTracking().AnyAsync(r => newRoles.Contains(r.Name!) && r.IsSystem);
            currentRoles = await users.GetRolesAsync(user);
            if (!user.IsDisabled && !addsSystemRole
                && await AdminProblems.HoldsSystemRoleAsync(db, user.Id)
                && !await AdminProblems.OtherActiveSystemAdminExistsAsync(db, user.Id))
                return AdminProblems.LastAdmin();
            var toRemove = currentRoles.Except(newRoles, StringComparer.Ordinal).ToList();
            var toAdd = newRoles.Except(currentRoles, StringComparer.Ordinal).ToList();
            // Gán hoặc gỡ vai trò có quyền admin:* chỉ dành cho người giữ vai trò hệ thống, kể cả với chính mình:
            // người chỉ có admin:users không được tự nâng mình lên quản lý vai trò hay xem nhật ký.
            if (await AdminProblems.AnyRoleHasAdminPermissionAsync(db, toRemove.Concat(toAdd))
                && !await AdminProblems.HoldsSystemRoleAsync(db, users.GetUserId(http.User) ?? ""))
                return AdminProblems.AdminRoleNeedsSystem();
            // Người không giữ vai trò hệ thống đã cấp mật khẩu cho tài khoản này và biết nó, kể cả khi sau đó mật khẩu đã được đổi
            // (người đổi có thể chính là người cấp): cấp quyền quản trị lúc này thì người đó đăng nhập thay được (I1, I1-bis).
            // Đọc lại trong transaction; lần ghi dưới còn so ConcurrencyStamp nên reset chen ngang cũng bị 409.
            if (toAdd.Count > 0
                && await db.Users.AsNoTracking().AnyAsync(u => u.Id == user.Id && u.PasswordIssuedByNonSystemAdmin)
                && await AdminProblems.AnyRoleHasAdminPermissionAsync(db, toAdd))
                return AdminProblems.TemporaryPassword(
                    "Mật khẩu của tài khoản này do người không giữ vai trò hệ thống cấp. Quản trị hệ thống cần đặt lại mật khẩu tài khoản trước khi cấp quyền quản trị.");

            user.FullName = profile.FullName;
            user.DepartmentCode = profile.DepartmentCode;
            // Mỗi lần lưu Identity sinh ConcurrencyStamp mới và so với bản đã đọc: 2 lần lưu chồng nhau thì người sau nhận 409.
            var result = await users.UpdateAsync(user);
            try
            {
                if (result.Succeeded && toRemove.Count > 0) result = await users.RemoveFromRolesAsync(user, toRemove);
                if (result.Succeeded && toAdd.Count > 0) result = await users.AddToRolesAsync(user, toAdd);
            }
            catch (InvalidOperationException)
            {
                return RoleGone(); // Identity ném khi vai trò không còn tồn tại.
            }
            if (!result.Succeeded) return AdminProblems.FromIdentity(result, Subject);
            await tx.CommitAsync();
        }

        var changes = new List<string>();
        if (before.FullName != user.FullName) changes.Add($"họ tên {before.FullName} → {user.FullName}");
        if (before.DepartmentCode != user.DepartmentCode) changes.Add($"phòng {before.DepartmentCode ?? "—"} → {user.DepartmentCode ?? "—"}");
        if (!currentRoles.Order(StringComparer.Ordinal).SequenceEqual(newRoles.Order(StringComparer.Ordinal)))
            changes.Add($"vai trò {RoleList(currentRoles)} → {RoleList(newRoles)}");
        await audit.WriteAsync(http, "user.update", AuditLog.Actor(http),
            $"Sửa tài khoản {user.UserName}: {(changes.Count == 0 ? "không đổi gì" : string.Join("; ", changes))}.");
        return Results.Ok(Summary(user, await RolesByUserAsync(db, user.Id), data));
    }

    /// <summary>Cấp mật khẩu tạm, bắt đổi ở lần đăng nhập sau, gỡ khoá tạm, huỷ mọi phiên cũ trong ≤ 1 phút.</summary>
    private static async Task<IResult> ResetPassword(string id, HttpContext http, UserManager<AppUser> users, AuthDbContext db, AuditLog audit)
    {
        var actorId = users.GetUserId(http.User) ?? "";
        if (id == actorId)
            return ApiProblem.Conflict("self_action", "Không tự đặt lại mật khẩu của mình. Dùng chức năng Đổi mật khẩu.");

        var temporaryPassword = PasswordGenerator.Generate();
        AppUser? user;
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable))
        {
            user = await users.FindByIdAsync(id);
            if (user is null) return UserNotFound();
            // Kiểm lại GuardPrivilegedTarget trong transaction: filter chạy trước, tài khoản có thể vừa được cấp admin:* ở giữa,
            // khi đó người chỉ có admin:users lại cầm mật khẩu tạm của tài khoản quản trị.
            var actorIsSystem = await AdminProblems.HoldsSystemRoleAsync(db, actorId);
            if (!actorIsSystem && await AdminProblems.UserHasAdminPermissionAsync(db, user.Id))
                return AdminProblems.PrivilegedTargetNeedsSystem();

            user.PasswordHash = users.PasswordHasher.HashPassword(user, temporaryPassword);
            user.MustChangePassword = true;
            // Người cấp biết mật khẩu tạm: ghi lại để chặn cấp quyền quản trị nếu người cấp không giữ vai trò hệ thống (I1-bis).
            user.PasswordIssuedByNonSystemAdmin = !actorIsSystem;
            user.LockoutEnd = null;
            user.AccessFailedCount = 0;
            // Đổi security stamp và lưu mọi thay đổi trên trong 1 lần ghi.
            var result = await users.UpdateSecurityStampAsync(user);
            if (!result.Succeeded) return AdminProblems.FromIdentity(result, Subject);
            await tx.CommitAsync();
        }

        await audit.WriteAsync(http, "user.reset_password", AuditLog.Actor(http), $"Đặt lại mật khẩu cho {user.UserName}.");
        return Results.Ok(new TemporaryPasswordDto(temporaryPassword));
    }

    /// <summary>Khoá tài khoản và huỷ mọi phiên của người đó trong ≤ 1 phút.</summary>
    private static async Task<IResult> Disable(string id, HttpContext http, UserManager<AppUser> users, AuthDbContext db, AuditLog audit)
    {
        if (id == users.GetUserId(http.User))
            return ApiProblem.Conflict("self_action", "Không thể tự khoá tài khoản của mình.");
        var user = await users.FindByIdAsync(id);
        if (user is null) return UserNotFound();
        // Khoá không mang concurrencyStamp: ghi chồng với việc người đó tự đổi mật khẩu hay đăng nhập thì đọc lại và thử lại,
        // không bắt admin bấm lại.
        for (var attempt = 1; ; attempt++)
        {
            if (user.IsDisabled) return Results.NoContent();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            if (await AdminProblems.HoldsSystemRoleAsync(db, user.Id) && !await AdminProblems.OtherActiveSystemAdminExistsAsync(db, user.Id))
                return AdminProblems.LastAdmin();
            user.IsDisabled = true;
            var result = await users.UpdateSecurityStampAsync(user);
            if (result.Succeeded)
            {
                await tx.CommitAsync();
                break;
            }
            if (attempt == 3 || !result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure)))
                return AdminProblems.FromIdentity(result, Subject);
            await tx.RollbackAsync();
            await db.Entry(user).ReloadAsync(http.RequestAborted);
        }

        await audit.WriteAsync(http, "user.disable", AuditLog.Actor(http), $"Khoá tài khoản {user.UserName}.");
        return Results.NoContent();
    }

    /// <summary>Mở khoá, gỡ luôn khoá tạm do nhập sai mật khẩu.</summary>
    private static async Task<IResult> Enable(string id, HttpContext http, UserManager<AppUser> users, AuditLog audit)
    {
        // Phiên của người đã bị khoá không tới được đây (SessionGuardMiddleware), nhưng vẫn chặn: tự mở khoá mình là tự thao tác.
        if (id == users.GetUserId(http.User))
            return ApiProblem.Conflict("self_action", "Không thể tự mở khoá tài khoản của mình.");
        var user = await users.FindByIdAsync(id);
        if (user is null) return UserNotFound();

        user.IsDisabled = false;
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        var result = await users.UpdateAsync(user);
        if (!result.Succeeded) return AdminProblems.FromIdentity(result, Subject);

        await audit.WriteAsync(http, "user.enable", AuditLog.Actor(http), $"Mở khoá tài khoản {user.UserName}.");
        return Results.NoContent();
    }

    private static async Task<Profile> ValidateProfileAsync(string? fullName, string? departmentCode, IReadOnlyList<string?>? roleIds,
        AuthDbContext db, IPortDataSource data, Dictionary<string, string[]> errors)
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

    private static async Task<Dictionary<string, List<RoleRefDto>>> RolesByUserAsync(AuthDbContext db, string? userId = null)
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

    private static UserSummaryDto Summary(AppUser u, Dictionary<string, List<RoleRefDto>> roles, IPortDataSource data) =>
        new(u.Id, u.UserName ?? "", u.FullName, AuthEndpoints.DepartmentOf(u.DepartmentCode, data),
            roles.GetValueOrDefault(u.Id) ?? [],
            u.IsDisabled ? "disabled" : u.LockoutEnd > DateTimeOffset.UtcNow ? "locked" : "active",
            u.MustChangePassword,
            IsoTime.Utc(u.LastLoginAt),
            u.ConcurrencyStamp ?? "");

    /// <summary>Tên hiện tại của các vai trò đã chọn, đọc lại trong transaction; null nếu có vai trò vừa bị xoá.</summary>
    private static async Task<List<string>?> FreshRolesAsync(AuthDbContext db, List<AppRole> chosen)
    {
        var ids = chosen.Select(r => r.Id).ToList();
        var names = await db.Roles.AsNoTracking().Where(r => ids.Contains(r.Id)).Select(r => r.Name!).ToListAsync();
        return names.Count == ids.Count ? names : null;
    }

    private static IResult RoleGone() =>
        ApiProblem.Validation("roleIds", "Có vai trò vừa bị xoá hoặc đổi tên. Tải lại danh sách vai trò rồi thử lại.");

    private static IResult Stale() =>
        ApiProblem.Conflict("concurrency_conflict", "Tài khoản vừa được người khác sửa. Tải lại rồi thử lại.");

    private static string RoleList(IEnumerable<string?> names) => "[" + string.Join(", ", names.Order(StringComparer.Ordinal)) + "]";

    private static IResult UserNotFound() => ApiProblem.NotFound("Không tìm thấy tài khoản.");

    private static IResult UserNameTaken(string userName) =>
        ApiProblem.Conflict("username_taken", $"Tên đăng nhập '{userName}' đã có người dùng.");
}
