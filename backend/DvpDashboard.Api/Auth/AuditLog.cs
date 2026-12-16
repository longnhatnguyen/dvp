namespace DvpDashboard.Api.Auth;

/// <summary>
/// Ghi nhật ký (contract mục 7). Dùng DbContext riêng, tách khỏi unit of work của request:
/// lần đăng nhập sai vẫn được ghi, và không vô tình lưu thay đổi dở dang của request.
/// Gọi sau khi thao tác chính đã commit, vì SQLite chỉ cho 1 transaction ghi tại một thời điểm.
/// </summary>
public sealed class AuditLog(IServiceScopeFactory scopes)
{
    public const int UserNameMaxLength = 64;
    public const int DetailMaxLength = 500;

    public async Task WriteAsync(HttpContext http, string action, string? userName, string detail)
    {
        var entry = new AuditEntry
        {
            AtUtc = DateTime.UtcNow,
            UserName = Truncate(userName ?? "", UserNameMaxLength),
            Action = action,
            Detail = Truncate(detail, DetailMaxLength),
            Ip = http.Connection.RemoteIpAddress?.ToString(),
        };

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        db.AuditEntries.Add(entry);
        // Không theo RequestAborted: client ngắt kết nối giữa chừng không được làm mất dòng nhật ký.
        await db.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>Người đang thao tác (tên đăng nhập trong phiên).</summary>
    public static string Actor(HttpContext http) => http.User.Identity?.Name ?? "";

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
