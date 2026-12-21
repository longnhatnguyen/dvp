using DvpDashboard.Api.Modules.Identity.Auth;
using Microsoft.AspNetCore.Identity;

namespace DvpDashboard.Api.Modules.Identity.Public;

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
