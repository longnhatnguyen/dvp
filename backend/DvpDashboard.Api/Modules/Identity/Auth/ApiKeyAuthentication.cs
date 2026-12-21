using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Shared;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace DvpDashboard.Api.Modules.Identity.Auth;

/// <summary>
/// Gọi API bằng khoá bí mật (contract v1.18 mục 19). Có header <see cref="Header"/> thì chỉ xác thực bằng khoá, cookie đi kèm bị bỏ qua
/// (<see cref="SelectorScheme"/> chọn scheme theo header). Không có header: mọi thứ như trước v1.18.
/// </summary>
public static class ApiKeyAuthentication
{
    public const string Header = "X-Api-Key";
    public const string Scheme = "ApiKey";
    /// <summary>Scheme mặc định: chuyển sang <see cref="Scheme"/> khi có header, sang cookie Identity khi không.</summary>
    public const string SelectorScheme = "dvp.selector";
    /// <summary>Claim nội bộ mang tên khoá. Chỉ tin khi identity được cấp bởi <see cref="Scheme"/> (cookie không thể mang identity đó).</summary>
    public const string KeyNameClaim = "dvp.api_key";
    /// <summary>HttpContext.Items: lý do từ chối khoá (chỉ vào nhật ký). Có mặt thì request bị trả 401 và tính vào hạn mức đăng nhập theo IP.</summary>
    public const string FailureKey = "dvp.api-key-failure";

    /// <summary>Tên khoá nếu request được xác thực bằng khoá, ngược lại null.</summary>
    public static string? KeyName(ClaimsPrincipal? user) =>
        user?.Identity is { IsAuthenticated: true, AuthenticationType: Scheme } ? user.FindFirst(KeyNameClaim)?.Value : null;

    public static bool IsRejected(HttpContext http) => http.Items.ContainsKey(FailureKey);

    public static Task WriteInvalidAsync(HttpContext http) =>
        ApiProblem.WriteAsync(http, StatusCodes.Status401Unauthorized, "api_key_invalid", "Khoá API không hợp lệ.");
}

/// <summary>
/// Kiểm khoá: SHA-256 của khoá (UTF-8) so với mọi hash đã cấu hình bằng phép so thời gian hằng, rồi hạn dùng, IP, tài khoản.
/// Khoá đúng nhận định danh của tài khoản <c>UserName</c> (id, tên, phòng, security stamp từ <see cref="AppClaimsPrincipalFactory"/>)
/// nhưng quyền là toàn bộ danh mục, không theo vai trò; không áp must_change_password. Không log khoá hay hash.
/// </summary>
public sealed class ApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    ApiKeyStore store,
    UserManager<AppUser> users,
    IUserClaimsPrincipalFactory<AppUser> claimsFactory,
    TimeProvider clock)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var values = Request.Headers[ApiKeyAuthentication.Header];
        if (values.Count != 1 || string.IsNullOrWhiteSpace(values[0]))
            return Reject("Khoá rỗng hoặc gửi nhiều giá trị");

        var presented = SHA256.HashData(Encoding.UTF8.GetBytes(values[0]!));
        ApiKey? key = null;
        // So hết mọi khoá, không dừng ở khoá khớp đầu tiên: thời gian không phụ thuộc vị trí khoá khớp.
        foreach (var candidate in store.Keys)
            if (CryptographicOperations.FixedTimeEquals(presented, candidate.Hash)) key = candidate;
        if (key is null) return Reject("Khoá không khớp khoá nào đã cấu hình");

        // Hết hạn từ 00:00 giờ Việt Nam ngày ExpiresAt.
        if (key.ExpiresAt is { } expiresAt && TosRules.TodayInVietnam(clock) >= expiresAt)
            return Reject($"Khoá '{key.Name}' đã hết hạn từ {expiresAt:yyyy-MM-dd}");
        if (key.AllowedIps.Count > 0
            && (Context.Connection.RemoteIpAddress is not { } remote || !key.AllowedIps.Contains(ApiKeyConfig.Normalize(remote))))
            return Reject($"Khoá '{key.Name}' gọi từ IP không được phép");

        var user = await users.FindByNameAsync(key.UserName);
        if (user is null) return Reject($"Khoá '{key.Name}': tài khoản '{key.UserName}' không tồn tại");
        // Khoá tài khoản là cách tắt khoá ngay. Khoá tạm do nhập sai mật khẩu (LockoutEnd) không tắt khoá API:
        // nếu không, ai cũng tắt được khoá bằng cách cố ý đăng nhập sai vào tài khoản đó.
        if (user.IsDisabled) return Reject($"Khoá '{key.Name}': tài khoản '{key.UserName}' đã bị khoá");

        var source = (ClaimsIdentity)(await claimsFactory.CreateAsync(user)).Identity!;
        var identity = new ClaimsIdentity(
            source.Claims.Where(c => c.Type is not (AppClaims.Permission or AppClaims.MustChangePassword)),
            Scheme.Name, source.NameClaimType, source.RoleClaimType);
        foreach (var permission in PermissionCatalog.All) identity.AddClaim(new Claim(AppClaims.Permission, permission));
        identity.AddClaim(new Claim(AppClaims.MustChangePassword, "false"));
        identity.AddClaim(new Claim(ApiKeyAuthentication.KeyNameClaim, key.Name));
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }

    /// <summary>Lý do để ở Items cho <see cref="ApiKeyGateMiddleware"/> ghi nhật ký; người gọi chỉ nhận một câu chung.</summary>
    private AuthenticateResult Reject(string reason)
    {
        Context.Items[ApiKeyAuthentication.FailureKey] = reason;
        return AuthenticateResult.Fail("api_key_invalid");
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties) => ApiKeyAuthentication.WriteInvalidAsync(Context);

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties) =>
        ApiProblem.WriteAsync(Context, StatusCodes.Status403Forbidden, "forbidden", "Bạn không có quyền thực hiện thao tác này.");
}

/// <summary>
/// Đặt sau UseRateLimiter (khoá sai vượt hạn mức đăng nhập theo IP nhận 429 trước), trước SessionGuard.
/// Khoá bị từ chối: ghi <c>auth.apikey.failed</c> kèm lý do rồi trả 401 ở mọi endpoint, kể cả endpoint không cần đăng nhập
/// (có header thì chỉ xác thực bằng khoá). Khoá đúng: ghi <c>auth.apikey</c> lần đầu mỗi khoá trong mỗi 10 phút.
/// </summary>
public sealed class ApiKeyGateMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext http, AuditLog audit)
    {
        if (http.Items[ApiKeyAuthentication.FailureKey] is string reason)
        {
            await audit.WriteAsync(http, "auth.apikey.failed", "", $"{reason}. {http.Request.Method} {http.Request.Path}");
            await ApiKeyAuthentication.WriteInvalidAsync(http);
            return;
        }
        if (ApiKeyAuthentication.KeyName(http.User) is { } keyName)
        {
            await audit.WriteViewAsync(http, "auth.apikey", AuditLog.Actor(http), $"Gọi API bằng khoá '{keyName}'.");
            // Khoá không phải phiên đăng nhập: không cho login, logout (đổi security stamp, đá mọi phiên web của tài khoản)
            // hay đổi mật khẩu bằng khoá.
            if (SessionEndpoints.Any(p => http.Request.Path.StartsWithSegments(p)))
            {
                await ApiProblem.WriteAsync(http, StatusCodes.Status403Forbidden, "forbidden", "Không dùng khoá API cho thao tác đăng nhập.");
                return;
            }
        }
        await next(http);
    }

    private static readonly PathString[] SessionEndpoints =
        ["/api/auth/login", "/api/auth/logout", "/api/auth/change-password"];
}
