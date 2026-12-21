using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Threading.RateLimiting;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace DvpDashboard.Api.Modules.Identity.Auth;

/// <summary>
/// Thư mục dữ liệu cục bộ (mặc định App_Data trong thư mục project, đã gitignore):
/// khoá Data Protection, file mật khẩu demo. Đổi bằng cấu hình <c>AppData:Path</c>. DB nằm ở SQL Server (<see cref="DashboardConnection"/>).
/// </summary>
public sealed record AppPaths(string DataDirectory, string KeysDirectory, string DemoAccountsFile)
{
    public static AppPaths From(IConfiguration config, IHostEnvironment env)
    {
        var dataDirectory = Path.GetFullPath(Path.Combine(env.ContentRootPath, config["AppData:Path"] ?? "App_Data"));
        return new AppPaths(dataDirectory, Path.Combine(dataDirectory, "keys"), Path.Combine(dataDirectory, "demo-accounts.txt"));
    }
}

/// <summary>
/// Claims của cookie phiên: id, tên, security stamp (lớp cha); vai trò và quyền hiệu lực (<see cref="EffectiveAccess"/>, gồm cả vai trò
/// qua nhóm, contract v1.16 mục 18.5); họ tên, mã phòng, cờ phải đổi mật khẩu. Chạy khi đăng nhập và mỗi lần làm mới claims (≤ 1 phút),
/// nên đổi nhóm, thành viên, vai trò của nhóm có hiệu lực trên phiên đang mở mà không huỷ phiên.
/// </summary>
public sealed class AppClaimsPrincipalFactory(UserManager<AppUser> userManager, IOptions<IdentityOptions> options, AuthDbContext db)
    : UserClaimsPrincipalFactory<AppUser>(userManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AppUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        var access = await EffectiveAccess.LoadAsync(db, user.Id);
        foreach (var role in access.RoleNames) identity.AddClaim(new Claim(Options.ClaimsIdentity.RoleClaimType, role));
        foreach (var permission in access.Permissions) identity.AddClaim(new Claim(AppClaims.Permission, permission));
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
/// Đếm lần nhập sai theo cài đặt bảo mật đang lưu (contract v1.16 mục 18.1) thay cho IdentityOptions cố định lúc khởi động:
/// số lần sai và thời gian khoá áp cho lần sai kế tiếp; khoá đang có giữ hạn cũ. Cùng thứ tự bước với bản gốc của Identity
/// (tăng bộ đếm; đủ ngưỡng thì đặt hạn khoá và xoá bộ đếm; lưu 1 lần). Login và change-password đều đi qua hàm này (chung bộ đếm, mục 5).
/// </summary>
public sealed class AppUserManager(
    IUserStore<AppUser> store,
    IOptions<IdentityOptions> optionsAccessor,
    IPasswordHasher<AppUser> passwordHasher,
    IEnumerable<IUserValidator<AppUser>> userValidators,
    IEnumerable<IPasswordValidator<AppUser>> passwordValidators,
    ILookupNormalizer keyNormalizer,
    IdentityErrorDescriber errors,
    IServiceProvider services,
    ILogger<UserManager<AppUser>> logger,
    SecuritySettingsStore settings)
    : UserManager<AppUser>(store, optionsAccessor, passwordHasher, userValidators, passwordValidators, keyNormalizer, errors, services, logger)
{
    public override async Task<IdentityResult> AccessFailedAsync(AppUser user)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(user);
        var lockoutStore = Store as IUserLockoutStore<AppUser>
            ?? throw new NotSupportedException("Store không hỗ trợ khoá tạm.");
        var current = await settings.GetAsync(CancellationToken);
        var count = await lockoutStore.IncrementAccessFailedCountAsync(user, CancellationToken);
        if (count >= current.LockoutAttempts)
        {
            await lockoutStore.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.Add(current.Lockout), CancellationToken);
            await lockoutStore.ResetAccessFailedCountAsync(user, CancellationToken);
        }
        return await UpdateUserAsync(user);
    }
}

/// <summary>
/// Như SecurityStampValidator của Identity, chỉ khác khi stamp đã cũ: từ chối phiên nhưng KHÔNG gửi Set-Cookie xoá.
/// Bản gốc gọi SignOut, nên một request cũ còn đang bay ngay sau khi người dùng đổi mật khẩu sẽ xoá mất cookie mới.
/// Tài khoản bị khoá hoặc không còn thì vẫn xoá cookie.
/// </summary>
public sealed class AppSecurityStampValidator(
    IOptions<SecurityStampValidatorOptions> options, SignInManager<AppUser> signInManager, ILoggerFactory logger, SecuritySettingsStore settings)
    : SecurityStampValidator<AppUser>(options, signInManager, logger)
{
    /// <summary>
    /// Làm mới claims cấp lại cookie (lớp cha đặt ShouldRenew). Cookie handler giữ khoảng ExpiresUtc − IssuedUtc của vé khi cấp lại, nên:
    /// phiên không trượt (vé AllowRefresh = false, hoặc cài đặt vừa tắt trượt) đặt IssuedUtc = bây giờ để giữ nguyên hạn tuyệt đối;
    /// phiên trượt lấy khoảng theo <c>sessionMinutes</c> đang lưu (contract v1.16 mục 18.1: cookie cấp sau khi lưu có hạn mới).
    /// Không làm vậy thì phiên "không trượt" vẫn được gia hạn mỗi phút qua đường làm mới claims.
    /// </summary>
    protected override async Task SecurityStampVerified(AppUser user, Microsoft.AspNetCore.Authentication.Cookies.CookieValidatePrincipalContext context)
    {
        await base.SecurityStampVerified(user, context);
        var current = await settings.GetAsync(context.HttpContext.RequestAborted);
        var now = TimeProvider.GetUtcNow();
        if (context.Properties.AllowRefresh == false || !current.SlidingSession)
            context.Properties.IssuedUtc = now;
        else if (context.Properties.IssuedUtc is { } issued)
            context.Properties.ExpiresUtc = issued + current.Session;
    }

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
        services.AddDbContext<AuthDbContext>((sp, o) => o.UseSqlServer(DashboardConnection.Get(sp.GetRequiredService<IConfiguration>()),
            sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", AuthDbContext.Schema)));

        services.AddIdentityCore<AppUser>(o =>
            {
                // Contract mục 5 (v1.15): ≥ 6 ký tự; chữ hoa và ký tự đặc biệt do PasswordPolicyValidator kiểm (hiểu Unicode).
                o.Password.RequiredLength = 6;
                o.Password.RequireDigit = false;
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
            .AddUserManager<AppUserManager>()
            .AddSignInManager<AppSignInManager>()
            .AddClaimsPrincipalFactory<AppClaimsPrincipalFactory>()
            .AddErrorDescriber<VietnameseIdentityErrorDescriber>()
            .AddPasswordValidator<PasswordPolicyValidator>();

        services.AddScoped<ISecurityStampValidator, AppSecurityStampValidator>();
        // Contract v1.18 mục 19: có header X-Api-Key thì chỉ xác thực bằng khoá (cookie đi kèm bị bỏ qua); không có thì cookie như cũ.
        services.AddAuthentication(ApiKeyAuthentication.SelectorScheme)
            .AddPolicyScheme(ApiKeyAuthentication.SelectorScheme, null, o => o.ForwardDefaultSelector = http =>
                http.Request.Headers.ContainsKey(ApiKeyAuthentication.Header) ? ApiKeyAuthentication.Scheme : IdentityConstants.ApplicationScheme)
            .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(ApiKeyAuthentication.Scheme, null)
            .AddIdentityCookies();
        // Cấu hình khoá sai thì không khởi động (contract mục 19). Đọc từ IConfiguration lúc tạo service để cấu hình ghi đè (test) có hiệu lực.
        services.AddOptions<ApiKeyOptions>()
            .Configure<IConfiguration>((o, c) => o.Keys = c.GetSection(ApiKeyOptions.Section).Get<List<ApiKeyEntry>>() ?? [])
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<ApiKeyOptions>, ApiKeyOptionsValidator>();
        services.AddSingleton<ApiKeyStore>();
        services.ConfigureApplicationCookie(o =>
        {
            o.Cookie.Name = "dvp.auth";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.SecurePolicy = securePolicy;
            // Mặc định khi chưa lưu cài đặt. Hạn thật của từng vé đặt ở OnSigningIn theo cài đặt bảo mật (contract v1.16 mục 18.1).
            o.ExpireTimeSpan = SecuritySettings.Default.Session;
            o.SlidingExpiration = true;
            // Mọi đường cấp cookie mới (đăng nhập, đổi mật khẩu) tính hạn từ bây giờ theo cài đặt đang lưu; AllowRefresh = false tắt trượt
            // cho riêng vé này. RefreshSignInAsync (đổi mật khẩu) truyền lại IssuedUtc của vé cũ nên phải đặt lại ở đây.
            o.Events.OnSigningIn = async ctx =>
            {
                var current = await ctx.HttpContext.RequestServices.GetRequiredService<SecuritySettingsStore>().GetAsync(ctx.HttpContext.RequestAborted);
                var now = (ctx.Options.TimeProvider ?? TimeProvider.System).GetUtcNow();
                ctx.Properties.IssuedUtc = now;
                ctx.Properties.ExpiresUtc = now + current.Session;
                ctx.Properties.AllowRefresh = current.SlidingSession;
            };
            // Gia hạn trượt: tắt trượt sau khi vé được cấp thì thôi gia hạn; có gia hạn thì lấy thời hạn đang lưu (cookie handler giữ khoảng
            // ExpiresUtc − IssuedUtc của vé, nên đổi ExpiresUtc ở đây là đổi thời hạn của cookie cấp lại).
            o.Events.OnCheckSlidingExpiration = async ctx =>
            {
                if (!ctx.ShouldRenew) return;
                var current = await ctx.HttpContext.RequestServices.GetRequiredService<SecuritySettingsStore>().GetAsync(ctx.HttpContext.RequestAborted);
                if (!current.SlidingSession) ctx.ShouldRenew = false;
                else if (ctx.Properties.IssuedUtc is { } issued) ctx.Properties.ExpiresUtc = issued + current.Session;
            };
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
            // Chống dò khoá API (contract v1.18 mục 19): request có X-Api-Key bị từ chối dùng chung hạn mức với đăng nhập theo IP.
            // Hạn mức theo tên chính sách không dùng chung bộ đếm với limiter khác, nên bộ đếm chung đặt ở đây: đếm cả lần gọi login
            // lẫn khoá sai. Login vẫn qua chính sách "login" như cũ (cùng giới hạn, nên đếm thêm ở đây không làm khác hành vi khi
            // chỉ có đăng nhập). Request khác không bị giới hạn ở đây.
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                ApiKeyAuthentication.IsRejected(http)
                || http.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == LoginRateLimitPolicy
                    ? RateLimitPartition.GetFixedWindowLimiter("login:" + ClientKey(http.Connection.RemoteIpAddress),
                        _ => PerMinute(config.GetValue("RateLimit:LoginPerMinute", 10)))
                    : RateLimitPartition.GetNoLimiter(""));
        });

        // Mọi endpoint cần đăng nhập, trừ endpoint đánh dấu AllowAnonymous (chỉ có login).
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<AuditLog>();
        services.AddSingleton<AccountLocks>();
        services.AddSingleton<SecuritySettingsStore>();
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
