using System.Data;
using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Admin;

/// <summary>
/// Quản lý vai trò (contract mục 6). Đổi quyền của vai trò không huỷ phiên; quyền mới có hiệu lực trong ≤ 1 phút
/// vì claims được đọc lại từ DB mỗi lần kiểm security stamp.
/// </summary>
internal static class RoleAdmin
{
    private const string Subject = "Vai trò";

    private sealed record RoleInput(string Name, string Description, List<string> Permissions);

    public static void Map(RouteGroupBuilder admin)
    {
        admin.MapGet("/roles", List).RequirePermission(Permissions.AdminUsers, Permissions.AdminRoles);
        admin.MapPost("/roles", Create).RequirePermission(Permissions.AdminRoles);
        admin.MapPut("/roles/{id}", Update).RequirePermission(Permissions.AdminRoles);
        admin.MapDelete("/roles/{id}", Delete).RequirePermission(Permissions.AdminRoles);
    }

    private static async Task<IResult> List(AuthDbContext db)
    {
        var roles = await db.Roles.AsNoTracking().ToListAsync();
        var permissions = await PermissionsByRoleAsync(db);
        var userCounts = await db.UserRoles.GroupBy(ur => ur.RoleId).Select(g => new { RoleId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RoleId, x => x.Count);
        return Results.Ok(roles
            .OrderByDescending(r => r.IsSystem).ThenBy(r => r.Name, StringComparer.Ordinal)
            .Select(r => ToDto(r, permissions.GetValueOrDefault(r.Id) ?? [], userCounts.GetValueOrDefault(r.Id)))
            .ToList());
    }

    private static async Task<IResult> Create(RoleRequest? body, HttpContext http, RoleManager<AppRole> roles,
        UserManager<AppUser> users, AuthDbContext db, AuditLog audit)
    {
        if (Validate(body) is not { } input) return ValidationOf(body);
        // Vai trò mang quyền admin:* chỉ người giữ vai trò hệ thống được tạo, sửa, xoá.
        if (input.Permissions.Any(IsAdminPermission) && !await ActorIsSystemAsync(http, users, db))
            return AdminProblems.AdminRoleNeedsSystem().ToResult();
        if (await roles.FindByNameAsync(input.Name) is not null) return NameTaken(input.Name);

        var role = new AppRole { Name = input.Name, Description = input.Description };
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            IdentityResult result;
            try
            {
                result = await roles.CreateAsync(role);
            }
            catch (DbUpdateException)
            {
                return NameTaken(input.Name); // Tạo trùng tên cùng lúc: chỉ mục unique chặn người đến sau.
            }
            if (!result.Succeeded) return AdminProblems.FromIdentity(result, Subject).ToResult();
            db.RoleClaims.AddRange(input.Permissions.Select(p => NewClaim(role.Id, p)));
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }

        await audit.WriteAsync(http, "role.create", AuditLog.Actor(http), $"Tạo vai trò '{role.Name}', quyền {PermissionList(input.Permissions)}.");
        return Results.Created((string?)null, ToDto(role, input.Permissions, 0));
    }

    private static async Task<IResult> Update(string id, RoleRequest? body, HttpContext http, RoleManager<AppRole> roles,
        UserManager<AppUser> users, AuthDbContext db, AuditLog audit)
    {
        var role = await roles.FindByIdAsync(id);
        if (role is null) return RoleNotFound();
        if (Validate(body) is not { } input || string.IsNullOrWhiteSpace(body!.ConcurrencyStamp))
            return ApiProblem.Validation(Errors(body, requireStamp: true));
        // Form mở trước khi người khác sửa vai trò này thì không được lưu đè, kẻo cấp lại quyền người kia vừa gỡ.
        if (body.ConcurrencyStamp != role.ConcurrencyStamp) return Stale();
        if (await roles.FindByNameAsync(input.Name) is { } other && other.Id != role.Id) return NameTaken(input.Name);
        // Vai trò hệ thống phải giữ quyền quản lý tài khoản và vai trò, nếu không có thể không còn ai sửa được quyền.
        if (role.IsSystem && !(input.Permissions.Contains(Permissions.AdminUsers) && input.Permissions.Contains(Permissions.AdminRoles)))
            return ApiProblem.Conflict("system_role", "Không bỏ được quyền quản lý tài khoản hoặc quản lý vai trò khỏi vai trò hệ thống.");

        var oldName = role.Name;
        List<string> oldPermissions;
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable))
        {
            var claims = await db.RoleClaims.Where(c => c.RoleId == role.Id && c.ClaimType == AppClaims.Permission).ToListAsync();
            oldPermissions = claims.Select(c => c.ClaimValue ?? "").ToList();
            // Vai trò có quyền admin:* trước hoặc sau khi sửa: chỉ người giữ vai trò hệ thống được sửa.
            if ((oldPermissions.Any(IsAdminPermission) || input.Permissions.Any(IsAdminPermission)) && !await ActorIsSystemAsync(http, users, db))
                return AdminProblems.AdminRoleNeedsSystem().ToResult();
            // Vai trò nhận thêm quyền admin:* thì mọi tài khoản đang giữ nó cũng nhận: không cho khi có tài khoản mà mật khẩu do người
            // không giữ vai trò hệ thống cấp (người đó đăng nhập thay được, I1-bis). Tính cả tài khoản bị khoá, vì mở khoá không đi qua bước kiểm này.
            if (input.Permissions.Any(p => IsAdminPermission(p) && !oldPermissions.Contains(p)))
            {
                var pending = await (from ur in db.UserRoles
                                     join u in db.Users on ur.UserId equals u.Id
                                     where ur.RoleId == role.Id && u.PasswordIssuedByNonSystemAdmin
                                     select u.Id).CountAsync();
                if (pending > 0)
                    return AdminProblems.TemporaryPassword(
                        $"Có {pending} tài khoản giữ vai trò này có mật khẩu do người không giữ vai trò hệ thống cấp. Quản trị hệ thống cần đặt lại mật khẩu các tài khoản đó trước khi thêm quyền quản trị cho vai trò.").ToResult();
            }

            role.Name = input.Name;
            role.Description = input.Description;
            var result = await roles.UpdateAsync(role);
            if (!result.Succeeded) return AdminProblems.FromIdentity(result, Subject).ToResult();

            db.RoleClaims.RemoveRange(claims.Where(c => !input.Permissions.Contains(c.ClaimValue ?? "")));
            db.RoleClaims.AddRange(input.Permissions.Where(p => !oldPermissions.Contains(p)).Select(p => NewClaim(role.Id, p)));
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }

        var changes = new List<string>();
        if (oldName != role.Name) changes.Add($"tên '{oldName}' → '{role.Name}'");
        if (!oldPermissions.Order(StringComparer.Ordinal).SequenceEqual(input.Permissions.Order(StringComparer.Ordinal)))
            changes.Add($"quyền {PermissionList(oldPermissions)} → {PermissionList(input.Permissions)}");
        await audit.WriteAsync(http, "role.update", AuditLog.Actor(http),
            $"Sửa vai trò '{role.Name}': {(changes.Count == 0 ? "chỉ sửa mô tả hoặc không đổi gì" : string.Join("; ", changes))}.");
        var userCount = await db.UserRoles.CountAsync(ur => ur.RoleId == role.Id);
        return Results.Ok(ToDto(role, input.Permissions, userCount));
    }

    private static async Task<IResult> Delete(string id, HttpContext http, RoleManager<AppRole> roles,
        UserManager<AppUser> users, AuthDbContext db, AuditLog audit)
    {
        var role = await roles.FindByIdAsync(id);
        if (role is null) return RoleNotFound();
        if (role.IsSystem) return ApiProblem.Conflict("system_role", "Không xoá được vai trò hệ thống.");
        if (await AdminProblems.RoleHasAdminPermissionAsync(db, role.Id) && !await ActorIsSystemAsync(http, users, db))
            return AdminProblems.AdminRoleNeedsSystem().ToResult();

        // Serializable để không ai kịp gán vai trò này cho tài khoản giữa lúc kiểm tra và lúc xoá.
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable))
        {
            var userCount = await db.UserRoles.CountAsync(ur => ur.RoleId == role.Id);
            if (userCount > 0)
                return ApiProblem.Conflict("role_in_use", $"Vai trò đang được gán cho {userCount} tài khoản. Gỡ vai trò khỏi các tài khoản đó trước.");
            var result = await roles.DeleteAsync(role);
            if (!result.Succeeded) return AdminProblems.FromIdentity(result, Subject).ToResult();
            await tx.CommitAsync();
        }

        await audit.WriteAsync(http, "role.delete", AuditLog.Actor(http), $"Xoá vai trò '{role.Name}'.");
        return Results.NoContent();
    }

    private static RoleInput? Validate(RoleRequest? body) => Errors(body).Count == 0
        ? new RoleInput(body!.Name!.Trim(), (body.Description ?? "").Trim(), Normalize(body.Permissions))
        : null;

    private static IResult ValidationOf(RoleRequest? body) => ApiProblem.Validation(Errors(body));

    private static Dictionary<string, string[]> Errors(RoleRequest? body, bool requireStamp = false)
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
    private static List<string> Normalize(IReadOnlyList<string?>? permissions)
    {
        var set = (permissions ?? []).Where(p => p is not null).ToHashSet(StringComparer.Ordinal);
        return Permissions.All.Select(p => p.Code).Where(set.Contains).ToList();
    }

    private static async Task<Dictionary<string, List<string>>> PermissionsByRoleAsync(AuthDbContext db)
    {
        var rows = await db.RoleClaims.Where(c => c.ClaimType == AppClaims.Permission).Select(c => new { c.RoleId, c.ClaimValue }).ToListAsync();
        return rows.GroupBy(r => r.RoleId).ToDictionary(g => g.Key, g => Normalize(g.Select(r => r.ClaimValue).ToList()));
    }

    private static async Task<bool> ActorIsSystemAsync(HttpContext http, UserManager<AppUser> users, AuthDbContext db) =>
        await AdminProblems.HoldsSystemRoleAsync(db, users.GetUserId(http.User) ?? "");

    private static bool IsAdminPermission(string permission) => permission.StartsWith("admin:", StringComparison.Ordinal);

    private static IdentityRoleClaim<string> NewClaim(string roleId, string permission) =>
        new() { RoleId = roleId, ClaimType = AppClaims.Permission, ClaimValue = permission };

    private static RoleDto ToDto(AppRole role, IReadOnlyList<string> permissions, int userCount) =>
        new(role.Id, role.Name ?? "", role.Description, permissions, userCount, role.IsSystem, role.ConcurrencyStamp ?? "");

    private static IResult Stale() => ApiProblem.Conflict("concurrency_conflict", "Vai trò vừa được người khác sửa. Tải lại rồi thử lại.");

    private static string PermissionList(IEnumerable<string> permissions) => "[" + string.Join(", ", permissions) + "]";

    private static IResult RoleNotFound() => ApiProblem.NotFound("Không tìm thấy vai trò.");

    private static IResult NameTaken(string name) => ApiProblem.Conflict("role_name_taken", $"Đã có vai trò tên '{name}'.");
}
