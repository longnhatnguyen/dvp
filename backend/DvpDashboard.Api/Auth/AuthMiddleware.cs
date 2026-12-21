using System.Collections.Concurrent;
using System.Security.Claims;
using DvpDashboard.Api.Contracts;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Auth;

/// <summary>Metadata: endpoint vẫn gọi được khi tài khoản phải đổi mật khẩu (login, me, change-password, logout).</summary>
public sealed class AllowDuringPasswordChange
{
    public static readonly AllowDuringPasswordChange Instance = new();
}

/// <summary>Metadata: endpoint không kiểm XSRF. Chỉ login: lúc đó chưa có phiên để gắn token.</summary>
public sealed class SkipXsrfCheck
{
    public static readonly SkipXsrfCheck Instance = new();
}

/// <summary>
/// Kiểm phiên với DB ở mọi request đã đăng nhập (1 truy vấn theo khoá chính): tài khoản không còn, đã bị khoá,
/// hoặc security stamp đã đổi (đăng xuất, đặt lại mật khẩu) thì phiên chết ngay ở request này, không chờ tới lần
/// làm mới claims (≤ 1 phút). Xoá cookie rồi đi tiếp như người chưa đăng nhập: endpoint cần đăng nhập trả 401,
/// còn login vẫn dùng được (người khác đăng nhập trên cùng trình duyệt).
/// Đặt sau UseAuthentication, trước UseAuthorization.
/// </summary>
public sealed class SessionGuardMiddleware(RequestDelegate next)
{
    /// <summary>Đánh dấu do AppSecurityStampValidator đặt: cookie bị bỏ vì tài khoản đang bị khoá.</summary>
    public const string DisabledAccountKey = "dvp.disabled-account";

    public async Task InvokeAsync(HttpContext http, AuthDbContext db, SignInManager<AppUser> signIn)
    {
        // Request bằng khoá API (v1.18 mục 19) không có phiên cookie: tài khoản đã kiểm trong ApiKeyAuthenticationHandler ngay ở request này.
        // Không được chạy phần dưới: SignOutAsync sẽ xoá cookie của trình duyệt dù cookie đó không liên quan tới khoá.
        if (ApiKeyAuthentication.KeyName(http.User) is not null)
        {
            await next(http);
            return;
        }
        if (http.Items.ContainsKey(DisabledAccountKey) && http.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is null)
        {
            http.Response.Cookies.Delete(AuthSetup.XsrfCookie, new CookieOptions { Path = "/" });
            await WriteDisabledAsync(http);
            return;
        }
        if (http.User.Identity?.IsAuthenticated == true)
        {
            var userId = http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var stamp = http.User.FindFirst(signIn.Options.ClaimsIdentity.SecurityStampClaimType)?.Value;
            var current = userId is null ? null : await db.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.IsDisabled, u.SecurityStamp })
                .FirstOrDefaultAsync(http.RequestAborted);
            if (current is null || current.IsDisabled)
            {
                // Tài khoản bị khoá hoặc không còn: xoá hẳn cookie.
                await signIn.SignOutAsync();
                http.Response.Cookies.Delete(AuthSetup.XsrfCookie, new CookieOptions { Path = "/" });
                http.User = new ClaimsPrincipal(new ClaimsIdentity());
                // Bị khoá thì báo rõ "disabled" (trừ login: người khác vẫn đăng nhập được trên trình duyệt này).
                if (current is not null && http.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is null)
                {
                    await WriteDisabledAsync(http);
                    return;
                }
            }
            else if (current.SecurityStamp != stamp)
            {
                // Stamp cũ (đã đăng xuất, đặt lại hoặc đổi mật khẩu): coi như chưa đăng nhập nhưng KHÔNG gửi Set-Cookie xoá.
                // Một request cũ còn đang bay sau khi người đó vừa đổi mật khẩu không được xoá mất cookie mới của họ.
                http.User = new ClaimsPrincipal(new ClaimsIdentity());
            }
        }
        await next(http);
    }

    private static Task WriteDisabledAsync(HttpContext http) =>
        ApiProblem.WriteAsync(http, StatusCodes.Status401Unauthorized, "disabled", "Tài khoản đã bị khoá. Liên hệ quản trị hệ thống.");
}

/// <summary>
/// Tuần tự hoá các lần kiểm mật khẩu của cùng 1 tài khoản. Không có khoá này, nhiều lần đăng nhập sai gửi cùng lúc
/// cùng đọc AccessFailedCount cũ, ghi đè nhau (lỗi concurrency bị Identity nuốt) và bộ đếm khoá tạm tăng ít hơn số lần sai.
/// Trong 1 tiến trình là đủ: API chạy 1 instance. Số khoá tối đa bằng số tài khoản.
/// </summary>
public sealed class AccountLocks
{
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.Ordinal);

    public async Task<IDisposable> AcquireAsync(string userId, CancellationToken ct = default)
    {
        var gate = _locks.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        return new Releaser(gate);
    }

    private sealed class Releaser(SemaphoreSlim gate) : IDisposable
    {
        private int _released;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0) gate.Release();
        }
    }
}

/// <summary>
/// Tài khoản có cờ phải đổi mật khẩu chỉ gọi được các endpoint có <see cref="AllowDuringPasswordChange"/>;
/// mọi API khác trả 403 must_change_password (contract mục 2). Đặt sau UseAuthorization để phiên hết hạn trả 401.
/// </summary>
public sealed class MustChangePasswordMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext http)
    {
        if (http.User.Identity?.IsAuthenticated == true
            && http.User.FindFirst(AppClaims.MustChangePassword)?.Value == "true"
            && http.GetEndpoint()?.Metadata.GetMetadata<AllowDuringPasswordChange>() is null)
        {
            return ApiProblem.WriteAsync(http, StatusCodes.Status403Forbidden, "must_change_password",
                "Bạn cần đổi mật khẩu trước khi tiếp tục.");
        }
        return next(http);
    }
}

/// <summary>
/// Chống CSRF: mọi POST/PUT/PATCH/DELETE vào /api, trừ login, phải gửi header X-XSRF-TOKEN khớp cookie XSRF-TOKEN
/// mà GET /api/auth/me đặt. Đặt sau UseAuthorization: phiên hết hạn trả 401 chứ không trả 400.
/// </summary>
public sealed class XsrfMiddleware(RequestDelegate next, IAntiforgery antiforgery)
{
    public async Task InvokeAsync(HttpContext http)
    {
        var method = http.Request.Method;
        var unsafeMethod = HttpMethods.IsPost(method) || HttpMethods.IsPut(method) || HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);
        if (unsafeMethod
            && http.Request.Path.StartsWithSegments("/api")
            && http.GetEndpoint()?.Metadata.GetMetadata<SkipXsrfCheck>() is null
            // Khoá API (v1.18 mục 19): không dùng cookie nên không có CSRF. Chỉ bỏ qua khi khoá ĐÃ được chấp nhận; header sai
            // đã bị trả 401 ở ApiKeyGateMiddleware, nên gửi kèm header rỗng/sai không lách được XSRF của phiên cookie.
            && ApiKeyAuthentication.KeyName(http.User) is null
            && !await antiforgery.IsRequestValidAsync(http))
        {
            await ApiProblem.WriteAsync(http, StatusCodes.Status400BadRequest, "xsrf_invalid",
                "Phiên làm việc không hợp lệ. Hãy tải lại trang rồi thử lại.");
            return;
        }
        await next(http);
    }
}

public static class PermissionFilter
{
    /// <summary>Chặn endpoint quản trị khi người gọi không có ít nhất 1 trong các quyền: 403 forbidden.</summary>
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, params string[] anyOf)
        where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(async (ctx, next) =>
            anyOf.Any(p => ctx.HttpContext.User.HasClaim(AppClaims.Permission, p))
                ? await next(ctx)
                : ApiProblem.Forbidden());
}
