using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Threading.RateLimiting;
using DvpDashboard.Api.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace DvpDashboard.Api.Auth;

/// <summary>
/// Thư mục dữ liệu cục bộ (mặc định App_Data trong thư mục project, đã gitignore):
/// DB tài khoản, khoá Data Protection, file mật khẩu demo. Đổi bằng cấu hình <c>AppData:Path</c>.
/// </summary>
public sealed record AppPaths(string DataDirectory, string KeysDirectory, string DemoAccountsFile, string AuthConnectionString)
{
    public static AppPaths From(IConfiguration config, IHostEnvironment env)
    {
        var dataDirectory = Path.GetFullPath(Path.Combine(env.ContentRootPath, config["AppData:Path"] ?? "App_Data"));
        var connection = new SqliteConnectionStringBuilder(
            config.GetConnectionString("Auth") ?? $"Data Source={Path.Combine(dataDirectory, "dvp-auth.db")}");
        // Đường dẫn tương đối tính từ thư mục project, không phải thư mục đang đứng khi chạy lệnh,
        // để DB không bị tạo ở chỗ ngoài .gitignore.
        if (connection.DataSource is { Length: > 0 } source && source != ":memory:" && !Path.IsPathRooted(source))
            connection.DataSource = Path.GetFullPath(Path.Combine(env.ContentRootPath, source));
        return new AppPaths(dataDirectory, Path.Combine(dataDirectory, "keys"), Path.Combine(dataDirectory, "demo-accounts.txt"),
            connection.ToString());
    }
}

/// <summary>Thêm vào cookie phiên: họ tên, mã phòng, cờ phải đổi mật khẩu. Vai trò và quyền (perm) do lớp cha thêm.</summary>
public sealed class AppClaimsPrincipalFactory(
    UserManager<AppUser> userManager, RoleManager<AppRole> roleManager, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<AppUser, AppRole>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AppUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(AppClaims.FullName, user.FullName));
        if (!string.IsNullOrEmpty(user.DepartmentCode))
            identity.AddClaim(new Claim(AppClaims.Department, user.DepartmentCode));
        identity.AddClaim(new Claim(AppClaims.MustChangePassword, user.MustChangePassword ? "true" : "false"));
        return identity;
    }
}

/// <summary>
/// Tài khoản bị khoá (IsDisabled) không bao giờ giữ hay nhận được phiên:
/// - kiểm security stamp (mỗi Auth:ClaimsRefreshSeconds) từ chối luôn phiên của tài khoản bị khoá;
/// - mọi đường cấp cookie (SignInAsync, RefreshSignInAsync...) đều đi qua SignInWithClaimsAsync và bị chặn ở đây.
/// Không chặn ở CanSignInAsync: chỗ đó chạy trước khi kiểm mật khẩu, sẽ làm lộ trạng thái "disabled" khi mật khẩu sai.
/// </summary>
public sealed class AppSignInManager(
    UserManager<AppUser> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<AppUser> claimsFactory,
    IOptions<IdentityOptions> optionsAccessor,
    ILogger<SignInManager<AppUser>> logger,
    Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider schemes,
    IUserConfirmation<AppUser> confirmation)
    : SignInManager<AppUser>(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
{
    public override async Task<bool> ValidateSecurityStampAsync(AppUser? user, string? securityStamp) =>
        user is { IsDisabled: false } && await base.ValidateSecurityStampAsync(user, securityStamp);

    public override Task SignInWithClaimsAsync(AppUser user, Microsoft.AspNetCore.Authentication.AuthenticationProperties? authenticationProperties,
        IEnumerable<Claim> additionalClaims) =>
        user.IsDisabled
            ? throw new InvalidOperationException("Không cấp phiên cho tài khoản đã bị khoá.")
            : base.SignInWithClaimsAsync(user, authenticationProperties, additionalClaims);
}

/// <summary>
/// Như SecurityStampValidator của Identity, chỉ khác khi stamp đã cũ: từ chối phiên nhưng KHÔNG gửi Set-Cookie xoá.
/// Bản gốc gọi SignOut, nên một request cũ còn đang bay ngay sau khi người dùng đổi mật khẩu sẽ xoá mất cookie mới.
/// Tài khoản bị khoá hoặc không còn thì vẫn xoá cookie.
/// </summary>
public sealed class AppSecurityStampValidator(
    IOptions<SecurityStampValidatorOptions> options, SignInManager<AppUser> signInManager, ILoggerFactory logger)
    : SecurityStampValidator<AppUser>(options, signInManager, logger)
{
    public override async Task ValidateAsync(Microsoft.AspNetCore.Authentication.Cookies.CookieValidatePrincipalContext context)
    {
        var issuedUtc = context.Properties.IssuedUtc;
        if (issuedUtc is not null && TimeProvider.GetUtcNow() - issuedUtc.Value <= Options.ValidationInterval) return;

        var principal = context.Principal;
        var user = await VerifySecurityStamp(principal);
        if (user is not null)
        {
            await SecurityStampVerified(user, context);
            return;
        }
        context.RejectPrincipal(); // đặt context.Principal = null, nên tra tài khoản theo principal đã giữ lại ở trên
        var current = principal is null ? null : await SignInManager.UserManager.GetUserAsync(principal);
        if (current is null || current.IsDisabled)
            await Microsoft.AspNetCore.Authentication.AuthenticationHttpContextExtensions.SignOutAsync(SignInManager.Context, IdentityConstants.ApplicationScheme);
        // Cookie hợp lệ về chữ ký của tài khoản đang bị khoá luôn nhận "disabled", kể cả khi stamp đã cũ (contract mục 1).
        if (current is { IsDisabled: true })
            context.HttpContext.Items[SessionGuardMiddleware.DisabledAccountKey] = true;
    }
}

public static class AuthSetup
{
    public const string LoginRateLimitPolicy = "login";
    public const string ApiRateLimitPolicy = "api";
    public const string XsrfHeader = "X-XSRF-TOKEN";
    public const string XsrfCookie = "XSRF-TOKEN";

    public static WebApplicationBuilder AddDvpAuth(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var config = builder.Configuration;
        // Development chạy http://localhost nên cookie theo request; mọi môi trường khác bắt buộc HTTPS.
        var securePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;

        // Đọc đường dẫn lúc tạo service, không lúc đăng ký, để cấu hình ghi đè (test) luôn có hiệu lực.
        services.AddSingleton(sp => AppPaths.From(sp.GetRequiredService<IConfiguration>(), sp.GetRequiredService<IHostEnvironment>()));
        services.AddDbContext<AuthDbContext>((sp, o) => o.UseSqlite(sp.GetRequiredService<AppPaths>().AuthConnectionString));

        services.AddIdentityCore<AppUser>(o =>
            {
                o.Password.RequiredLength = 10;
                o.Password.RequireDigit = true;
                o.Password.RequireLowercase = false;
                o.Password.RequireUppercase = false;
                o.Password.RequireNonAlphanumeric = false;
                o.Password.RequiredUniqueChars = 1;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                o.Lockout.AllowedForNewUsers = true;
                o.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyz0123456789._-";
            })
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<AuthDbContext>()
            .AddSignInManager<AppSignInManager>()
            .AddClaimsPrincipalFactory<AppClaimsPrincipalFactory>()
            .AddErrorDescriber<VietnameseIdentityErrorDescriber>()
            .AddPasswordValidator<LetterPasswordValidator>();

        services.AddScoped<ISecurityStampValidator, AppSecurityStampValidator>();
        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.ConfigureApplicationCookie(o =>
        {
            o.Cookie.Name = "dvp.auth";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.SecurePolicy = securePolicy;
            o.ExpireTimeSpan = TimeSpan.FromMinutes(60);
            o.SlidingExpiration = true;
            // Đây là API: trả 401/403 kèm ProblemDetails, không chuyển hướng sang trang đăng nhập.
            // Giữ nguyên Events.OnValidatePrincipal (kiểm security stamp) do AddIdentityCookies gắn.
            o.Events.OnRedirectToLogin = ctx => ApiProblem.WriteAsync(ctx.HttpContext, StatusCodes.Status401Unauthorized,
                "unauthenticated", "Bạn chưa đăng nhập hoặc phiên làm việc đã hết hạn.");
            o.Events.OnRedirectToAccessDenied = ctx => ApiProblem.WriteAsync(ctx.HttpContext, StatusCodes.Status403Forbidden,
                "forbidden", "Bạn không có quyền thực hiện thao tác này.");
        });
        // Claims (quyền, phòng, cờ đổi mật khẩu) đọc lại từ DB sau mỗi khoảng này; khoá tài khoản hay đổi quyền có hiệu lực trong ≤ 1 phút.
        services.Configure<SecurityStampValidatorOptions>(o =>
            o.ValidationInterval = TimeSpan.FromSeconds(Math.Max(0, config.GetValue("Auth:ClaimsRefreshSeconds", 60))));

        // Khoá lưu ra đĩa để cookie còn hiệu lực sau khi khởi động lại. Tên ứng dụng cố định để khoá không phụ thuộc đường dẫn cài đặt.
        services.AddDataProtection().SetApplicationName("DvpDashboard");
        services.AddOptions<KeyManagementOptions>().Configure<AppPaths, ILoggerFactory>((o, paths, loggers) =>
            o.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(paths.KeysDirectory), loggers));

        services.AddAntiforgery(o =>
        {
            o.HeaderName = XsrfHeader;
            o.Cookie.Name = "dvp.af";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.SecurePolicy = securePolicy;
        });

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = (ctx, _) =>
            {
                var extensions = new Dictionary<string, object?>();
                if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    var seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
                    ctx.HttpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
                    extensions["retryAfterSeconds"] = seconds;
                }
                var title = ctx.HttpContext.Request.Path.StartsWithSegments("/api/auth/login")
                    ? "Máy này đăng nhập quá nhiều lần trong 1 phút. Vui lòng thử lại sau."
                    : "Bạn gửi quá nhiều yêu cầu trong 1 phút. Vui lòng thử lại sau.";
                return new ValueTask(ApiProblem.WriteAsync(ctx.HttpContext, StatusCodes.Status429TooManyRequests, "rate_limited", title, extensions));
            };
            // Cửa sổ cố định theo địa chỉ máy. Sau reverse proxy cần ForwardedHeaders, nếu không mọi người dùng chung 1 hạn mức.
            o.AddPolicy(LoginRateLimitPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
                ClientKey(http.Connection.RemoteIpAddress),
                _ => PerMinute(config.GetValue("RateLimit:LoginPerMinute", 10))));
            // Dashboard và meta: theo người dùng (phiên đã xác thực), để một phiên không làm nghẽn API và nhật ký.
            // UseRateLimiter đặt sau UseAuthentication nên đã có http.User.
            o.AddPolicy(ApiRateLimitPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
                http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value is { } userId
                    ? "user:" + userId
                    : "ip:" + ClientKey(http.Connection.RemoteIpAddress),
                _ => PerMinute(config.GetValue("RateLimit:ApiPerMinute", 300))));
        });

        // Mọi endpoint cần đăng nhập, trừ endpoint đánh dấu AllowAnonymous (chỉ có login).
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<AuditLog>();
        services.AddSingleton<AccountLocks>();
        return builder;
    }

    private static FixedWindowRateLimiterOptions PerMinute(int limit) =>
        new() { PermitLimit = Math.Max(1, limit), Window = TimeSpan.FromMinutes(1), QueueLimit = 0 };

    /// <summary>
    /// Khoá hạn mức theo máy: IPv4-mapped (::ffff:a.b.c.d) quy về IPv4; IPv6 gom theo tiền tố /64, vì một máy thường
    /// có cả dải /64 và đổi địa chỉ tuỳ ý trong dải đó để lách hạn mức.
    /// </summary>
    public static string ClientKey(IPAddress? address)
    {
        if (address is null) return "unknown";
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (address.AddressFamily != AddressFamily.InterNetworkV6) return address.ToString();
        var bytes = address.GetAddressBytes();
        return Convert.ToHexString(bytes, 0, 8) + "::/64";
    }
}
