using System.Globalization;
using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using DvpDashboard.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Admin;

/// <summary>
/// API quản trị (contract mục 6, 7). Mỗi endpoint tự khai quyền bằng <see cref="PermissionFilter.RequirePermission"/>;
/// filter chạy sau middleware bắt đổi mật khẩu, nên tài khoản phải đổi mật khẩu luôn nhận must_change_password trước.
/// </summary>
public static class AdminEndpoints
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    private const int MaxAuditDays = 366;

    public static RouteGroupBuilder MapAdminEndpoints(this RouteGroupBuilder api)
    {
        var admin = api.MapGroup("/admin");
        admin.MapGet("/departments", (IPortDataSource data) => data.Departments.Select(d => new DepartmentDto(d.Code, d.Name)).ToList())
            .RequirePermission(Permissions.AdminUsers);
        admin.MapGet("/permissions", () => Permissions.All).RequirePermission(Permissions.AdminRoles);
        admin.MapGet("/audit", QueryAudit).RequirePermission(Permissions.AdminAudit);
        UserAdmin.Map(admin);
        RoleAdmin.Map(admin);
        return admin;
    }

    /// <summary>
    /// Nhật ký, mới nhất trước. from/to tính theo ngày giờ Việt Nam (UTC+7), lấy cả 2 đầu, mặc định 7 ngày gần nhất.
    /// user: chứa chuỗi, không phân biệt hoa thường. action: khớp đúng hoặc khớp tiền tố trước dấu chấm.
    /// </summary>
    private static async Task<IResult> QueryAudit(string? from, string? to, string? user, string? action, string? page, string? pageSize,
        AuthDbContext db)
    {
        var errors = new Dictionary<string, string[]>();
        var fromDate = ParseDate(from, "from", errors);
        var toDate = ParseDate(to, "to", errors);
        var pageNumber = ParseInt(page, 1, 1, int.MaxValue, "page", "Trang phải là số nguyên từ 1 trở lên.", errors);
        var size = ParseInt(pageSize, 50, 1, 100, "pageSize", "Số dòng mỗi trang phải từ 1 đến 100.", errors);
        var end = toDate ?? DateOnly.FromDateTime(DateTime.UtcNow + VietnamOffset);
        var start = fromDate ?? DateOnly.FromDayNumber(Math.Max(0, end.DayNumber - 6)); // to=0001-01-01 không được làm tràn
        if (!errors.ContainsKey("from") && !errors.ContainsKey("to"))
        {
            // Giới hạn khoảng ngày: tránh tràn khi đổi múi giờ (0001-01-01, 9999-12-31) và truy vấn quét cả bảng.
            if (start.Year < 2000 || end.Year > 2100) errors["from"] = ["Ngày phải nằm trong khoảng năm 2000–2100."];
            else if (start > end) errors["from"] = ["Ngày bắt đầu phải trước hoặc bằng ngày kết thúc."];
            else if (end.DayNumber - start.DayNumber + 1 > MaxAuditDays) errors["to"] = [$"Khoảng ngày tối đa {MaxAuditDays} ngày."];
        }
        if (errors.Count > 0) return ApiProblem.Validation(errors);

        var fromUtc = start.ToDateTime(TimeOnly.MinValue) - VietnamOffset;
        var toUtcExclusive = end.AddDays(1).ToDateTime(TimeOnly.MinValue) - VietnamOffset;
        var query = db.AuditEntries.AsNoTracking().Where(e => e.AtUtc >= fromUtc && e.AtUtc < toUtcExclusive);
        if (!string.IsNullOrWhiteSpace(user))
        {
            var term = user.Trim().ToLowerInvariant();
            query = query.Where(e => e.UserName.ToLower().Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(action))
        {
            var exact = action.Trim();
            var prefix = exact + ".";
            query = query.Where(e => e.Action == exact || e.Action.StartsWith(prefix));
        }

        var total = await query.CountAsync();
        // Tính bằng long: page lớn (vd 2147483647) nhân pageSize tràn int, ra số âm và trả nhầm trang 1.
        var skip = (long)(pageNumber - 1) * size;
        if (skip >= total) return Results.Ok(new AuditPageDto([], total));
        var rows = await query
            .OrderByDescending(e => e.AtUtc).ThenByDescending(e => e.Id)
            .Skip((int)skip).Take(size)
            .Select(e => new { e.AtUtc, e.UserName, e.Action, e.Detail, e.Ip })
            .ToListAsync();
        return Results.Ok(new AuditPageDto(rows.Select(e => new AuditDto(IsoTime.Utc(e.AtUtc), e.UserName, e.Action, e.Detail, e.Ip)).ToList(), total));
    }

    private static DateOnly? ParseDate(string? raw, string field, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        if (DateOnly.TryParseExact(raw.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return date;
        errors[field] = ["Ngày phải có dạng yyyy-MM-dd."];
        return null;
    }

    private static int ParseInt(string? raw, int fallback, int min, int max, string field, string message, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(raw)) return fallback;
        if (int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= min && value <= max) return value;
        errors[field] = [message];
        return fallback;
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

    /// <summary>Tài khoản có giữ vai trò hệ thống không.</summary>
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
