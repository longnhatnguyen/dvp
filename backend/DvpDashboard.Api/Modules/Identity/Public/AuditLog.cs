using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using DvpDashboard.Api.Modules.Identity.Auth;

namespace DvpDashboard.Api.Modules.Identity.Public;

/// <summary>
/// Ghi nhật ký (contract mục 7). Dùng DbContext riêng, tách khỏi unit of work của request:
/// lần đăng nhập sai vẫn được ghi, và không vô tình lưu thay đổi dở dang của request.
/// Gọi sau khi thao tác chính đã commit: kết nối riêng ghi vào bảng mà transaction đang mở có thể còn giữ khoá.
/// (v1.16) Mọi dòng có HTTP request ghi kèm User-Agent của request đó (mục 18.2); việc chạy nền (đồng bộ tự động) ghi null.
/// </summary>
public sealed class AuditLog(IServiceScopeFactory scopes, TimeProvider time, IHttpContextAccessor httpContext)
{
    public const int UserNameMaxLength = 64;
    public const int DetailMaxLength = 500;
    public const int UserAgentMaxLength = 256;

    /// <summary>Lần xem cùng nội dung chỉ ghi 1 dòng trong khoảng này (chống một phiên làm ngập nhật ký).</summary>
    public static readonly TimeSpan ViewDedupWindow = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<string, DateTimeOffset> _lastViews = new(StringComparer.Ordinal);

    public Task WriteAsync(HttpContext http, string action, string? userName, string detail) =>
        WriteCoreAsync(http.Connection.RemoteIpAddress?.ToString(), UserAgentOf(http), action, userName, WithApiKey(http, action, detail));

    /// <summary>
    /// Cho handler không cầm HttpContext: IP lấy sẵn ở endpoint (<see cref="Admin.AdminActor"/>). User-Agent lấy từ request đang chạy
    /// (handler chạy trong request đó); không có request thì null.
    /// </summary>
    public Task WriteAsync(string? ip, string action, string? userName, string detail) => httpContext.HttpContext is { } http
        ? WriteCoreAsync(ip, UserAgentOf(http), action, userName, WithApiKey(http, action, detail))
        : WriteCoreAsync(ip, null, action, userName, detail);

    /// <summary>
    /// Thao tác làm bằng khoá API (contract v1.18 mục 19): ghi như thao tác của tài khoản <c>UserName</c>, thêm <c>apiKey: &lt;Name&gt;</c>
    /// vào cuối chi tiết (cắt phần đầu nếu dài, để tên khoá luôn còn). Dòng <c>auth.apikey*</c> đã tự nêu tên khoá.
    /// </summary>
    private static string WithApiKey(HttpContext http, string action, string detail)
    {
        if (ApiKeyAuthentication.KeyName(http.User) is not { } keyName || action.StartsWith("auth.apikey", StringComparison.Ordinal))
            return detail;
        var suffix = Clean($" [apiKey: {keyName}]", DetailMaxLength);
        return Clean(detail, DetailMaxLength - suffix.Length) + suffix;
    }

    /// <summary>User-Agent đã bỏ ký tự điều khiển, cắt <see cref="UserAgentMaxLength"/>; trống thì null.</summary>
    public static string? UserAgentOf(HttpContext http) =>
        Clean(http.Request.Headers.UserAgent.ToString(), UserAgentMaxLength).Trim() is { Length: > 0 } ua ? ua : null;

    private async Task WriteCoreAsync(string? ip, string? userAgent, string action, string? userName, string detail)
    {
        var entry = new AuditEntry
        {
            AtUtc = time.GetUtcNow().UtcDateTime,
            UserName = Clean(userName ?? "", UserNameMaxLength),
            Action = action,
            Detail = Clean(detail, DetailMaxLength),
            Ip = ip,
            UserAgent = userAgent,
        };

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        db.AuditEntries.Add(entry);
        // Không theo RequestAborted: client ngắt kết nối giữa chừng không được làm mất dòng nhật ký.
        await db.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>
    /// Ghi lần xem số liệu (view.workforce, view.finance): cùng người, cùng action, cùng nội dung (kỳ, so sánh, phạm vi)
    /// thì chỉ ghi 1 dòng mỗi <see cref="ViewDedupWindow"/>. Bộ nhớ trong tiến trình là đủ: khởi động lại thì ghi lại từ đầu.
    /// </summary>
    public async Task WriteViewAsync(HttpContext http, string action, string userName, string detail)
    {
        var now = time.GetUtcNow();
        // Cùng người nhưng từ máy khác là một dấu vết khác, phải có dòng riêng.
        // Xem bằng khoá API là dấu vết khác với xem bằng cookie của cùng tài khoản (contract mục 19).
        var key = $"{userName}\n{action}\n{detail}\n{http.Connection.RemoteIpAddress}\n{ApiKeyAuthentication.KeyName(http.User)}";
        if (_lastViews.TryGetValue(key, out var last) && now - last < ViewDedupWindow) return;
        await WriteAsync(http, action, userName, detail);
        // Chỉ đánh dấu sau khi ghi thành công: ghi lỗi thì lần xem sau vẫn được ghi.
        _lastViews[key] = now;
        if (_lastViews.Count > 10_000) Prune(now);
    }

    /// <summary>Người đang thao tác (tên đăng nhập trong phiên).</summary>
    public static string Actor(HttpContext http) => http.User.Identity?.Name ?? "";

    /// <summary>
    /// Bỏ ký tự điều khiển (CR, LF...), ký tự định dạng Unicode (zero-width, đảo chiều) và ký tự xuống dòng Unicode,
    /// rồi cắt độ dài. Chuỗi người dùng gõ (tên đăng nhập sai) không được giả mạo dòng hay đảo hiển thị trong nhật ký.
    /// </summary>
    public static string Clean(string value, int max)
    {
        var sb = new StringBuilder(Math.Min(value.Length, max));
        foreach (var c in value)
        {
            if (sb.Length == max) break;
            var category = char.GetUnicodeCategory(c);
            if (category is UnicodeCategory.Control or UnicodeCategory.Format
                or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator) continue;
            sb.Append(c);
        }
        if (sb.Length > 0 && char.IsHighSurrogate(sb[^1])) sb.Length--; // không cắt đôi cặp surrogate
        return sb.ToString();
    }

    private void Prune(DateTimeOffset now)
    {
        foreach (var (key, last) in _lastViews)
            if (now - last >= ViewDedupWindow) _lastViews.TryRemove(key, out _);
    }
}
