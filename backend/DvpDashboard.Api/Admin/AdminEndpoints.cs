using DvpDashboard.Api.Admin.Audit;
using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using DvpDashboard.Api.Data;
using Mediator;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Admin;

/// <summary>
/// API quản trị (contract mục 6, 7). Mỗi endpoint tự khai quyền bằng <see cref="PermissionFilter.RequirePermission"/>;
/// filter chạy sau middleware bắt đổi mật khẩu, nên tài khoản phải đổi mật khẩu luôn nhận must_change_password trước.
/// </summary>
public static class AdminEndpoints
{
    public static RouteGroupBuilder MapAdminEndpoints(this RouteGroupBuilder api)
    {
        var admin = api.MapGroup("/admin");
        admin.MapGet("/permissions", PermissionCatalog.Tree).RequirePermission(Permissions.AdminRoles);
        admin.MapGet("/audit", async (string? from, string? to, string? user, string? action, string? page, string? pageSize, string? sort,
                string? dir, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetAuditPageQuery(from, to, user, action, page, pageSize, sort, dir), ct)).ToResult(value => Results.Ok(value)))
            .RequirePermission(Permissions.AdminAudit);
        // Lịch sử đăng nhập (v1.16 mục 18.2): nhật ký lọc sẵn 4 action đăng nhập/đăng xuất, cùng quyền với nhật ký.
        admin.MapGet("/login-history", async (string? from, string? to, string? user, string? result, string? page, string? pageSize,
                string? sort, string? dir, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetLoginHistoryQuery(from, to, user, result, page, pageSize, sort, dir), ct)).ToResult(value => Results.Ok(value)))
            .RequirePermission(Permissions.AdminAudit);
        UserAdmin.Map(admin);
        RoleAdmin.Map(admin);
        OrgAdmin.Map(admin);
        GroupAdmin.Map(admin);
        SettingsAdmin.Map(admin);
        return admin;
    }
}

/// <summary>Lỗi dùng chung của API quản trị.</summary>
internal static class AdminProblems
{
    public static ApiError LastAdmin() => ApiError.Conflict("last_admin",
        "Thao tác này làm hệ thống không còn tài khoản quản trị nào đang hoạt động.");

    /// <summary>Đổi IdentityResult lỗi thành lỗi theo contract.</summary>
    public static ApiError FromIdentity(IdentityResult result, string subject)
    {
        var codes = result.Errors.Select(e => e.Code).ToHashSet(StringComparer.Ordinal);
        if (codes.Contains(nameof(IdentityErrorDescriber.ConcurrencyFailure)))
            return ApiError.Conflict("concurrency_conflict", $"{subject} vừa được người khác sửa. Tải lại rồi thử lại.");
        if (codes.Contains(nameof(IdentityErrorDescriber.DuplicateUserName)))
            return ApiError.Conflict("username_taken", "Tên đăng nhập đã có người dùng.");
        if (codes.Contains(nameof(IdentityErrorDescriber.DuplicateRoleName)))
            return ApiError.Conflict("role_name_taken", "Đã có vai trò cùng tên.");
        var messages = result.Errors.Select(e => e.Description).ToArray();
        return ApiError.Validation(new Dictionary<string, string[]> { ["request"] = messages }, messages.FirstOrDefault() ?? "Dữ liệu chưa hợp lệ.");
    }

    public static ApiError AdminRoleNeedsSystem() => ApiError.Forbidden(
        "Chỉ tài khoản giữ vai trò hệ thống mới được gán, gỡ hoặc đổi quyền quản trị của vai trò.");

    /// <summary>
    /// Cấp quyền admin:* cho tài khoản có mật khẩu do người không giữ vai trò hệ thống cấp (VAN_DIJK I1, I1-bis;
    /// <see cref="AppUser.PasswordIssuedByNonSystemAdmin"/>). Khác <see cref="AdminRoleNeedsSystem"/> (403, lỗi của người thao tác):
    /// đây là 409 vì trạng thái của tài khoản đích, người giữ vai trò hệ thống cũng bị chặn cho tới khi chính họ đặt lại mật khẩu.
    /// </summary>
    public static ApiError TemporaryPassword(string title) => ApiError.Conflict("temporary_password", title);

    public static ApiError PrivilegedTargetNeedsSystem() => ApiError.Forbidden(
        "Tài khoản này có quyền quản trị. Chỉ tài khoản giữ vai trò hệ thống mới được thao tác.");

    /// <summary>Tài khoản đang giữ vai trò nào có quyền admin:* không.</summary>
    public static Task<bool> UserHasAdminPermissionAsync(AuthDbContext db, string userId) =>
        (from ur in db.UserRoles
         join c in db.RoleClaims on ur.RoleId equals c.RoleId
         where ur.UserId == userId && c.ClaimType == AppClaims.Permission && c.ClaimValue!.StartsWith("admin:")
         select c.Id).AnyAsync();

    /// <summary>Vai trò (theo id) có quyền admin:* không.</summary>
    public static Task<bool> RoleHasAdminPermissionAsync(AuthDbContext db, string roleId) =>
        db.RoleClaims.AnyAsync(c => c.RoleId == roleId && c.ClaimType == AppClaims.Permission && c.ClaimValue!.StartsWith("admin:"));

    /// <summary>Trong các vai trò (theo tên) có vai trò nào mang quyền admin:* không.</summary>
    public static Task<bool> AnyRoleHasAdminPermissionAsync(AuthDbContext db, IEnumerable<string> roleNames)
    {
        var names = roleNames.ToList();
        return (from c in db.RoleClaims
                join r in db.Roles on c.RoleId equals r.Id
                where names.Contains(r.Name!) && c.ClaimType == AppClaims.Permission && c.ClaimValue!.StartsWith("admin:")
                select c.Id).AnyAsync();
    }

    /// <summary>
    /// Trong các tài khoản (theo id) có ai đang giữ quyền admin:* không. Chỉ xét vai trò gán thẳng: nhóm không mang quyền quản trị
    /// (contract v1.16 mục 18.5), và "đang giữ quyền quản trị" phải là trạng thái người giữ vai trò hệ thống kiểm soát được.
    /// </summary>
    public static Task<bool> AnyUserHasAdminPermissionAsync(AuthDbContext db, IReadOnlyCollection<string> userIds) =>
        (from ur in db.UserRoles
         join c in db.RoleClaims on ur.RoleId equals c.RoleId
         where userIds.Contains(ur.UserId) && c.ClaimType == AppClaims.Permission && c.ClaimValue!.StartsWith("admin:")
         select c.Id).AnyAsync();

    /// <summary>Trong các vai trò (theo id) có vai trò nào mang quyền admin:* không.</summary>
    public static Task<bool> AnyRoleIdHasAdminPermissionAsync(AuthDbContext db, IReadOnlyCollection<string> roleIds) =>
        db.RoleClaims.AnyAsync(c => roleIds.Contains(c.RoleId) && c.ClaimType == AppClaims.Permission && c.ClaimValue!.StartsWith("admin:"));

    /// <summary>Tài khoản có giữ vai trò hệ thống không (chỉ vai trò gán thẳng, không tính nhóm).</summary>
    public static Task<bool> HoldsSystemRoleAsync(AuthDbContext db, string userId) =>
        (from ur in db.UserRoles
         join r in db.Roles on ur.RoleId equals r.Id
         where ur.UserId == userId && r.IsSystem
         select ur.UserId).AnyAsync();

    /// <summary>Còn tài khoản nào khác (chưa bị khoá) giữ vai trò hệ thống không.</summary>
    public static Task<bool> OtherActiveSystemAdminExistsAsync(AuthDbContext db, string userId) =>
        (from ur in db.UserRoles
         join r in db.Roles on ur.RoleId equals r.Id
         join u in db.Users on ur.UserId equals u.Id
         where r.IsSystem && !u.IsDisabled && u.Id != userId
         select u.Id).AnyAsync();
}

/// <summary>
/// Người đang thao tác, lấy từ phiên ở endpoint để handler quản trị không cầm HttpContext:
/// id (kiểm vai trò hệ thống, tự thao tác), tên (nhật ký), IP (nhật ký).
/// </summary>
public sealed record AdminActor(string Id, string UserName, string? Ip)
{
    /// <summary>
    /// Minimal API gọi hàm này để bind tham số kiểu <see cref="AdminActor"/>; không bao giờ trả null nên không sinh 400.
    /// Lấy UserManager từ RequestServices vì BindAsync không nhận DI qua tham số; chỉ đọc claim, không truy vấn DB.
    /// </summary>
    public static ValueTask<AdminActor?> BindAsync(HttpContext http)
    {
        var users = http.RequestServices.GetRequiredService<UserManager<AppUser>>();
        return ValueTask.FromResult<AdminActor?>(
            new AdminActor(users.GetUserId(http.User) ?? "", AuditLog.Actor(http), http.Connection.RemoteIpAddress?.ToString()));
    }
}
