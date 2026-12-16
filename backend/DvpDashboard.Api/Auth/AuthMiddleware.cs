using DvpDashboard.Api.Contracts;
using Microsoft.AspNetCore.Antiforgery;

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
    public static RouteHandlerBuilder RequirePermission(this RouteHandlerBuilder builder, params string[] anyOf) =>
        builder.AddEndpointFilter(async (ctx, next) =>
            anyOf.Any(p => ctx.HttpContext.User.HasClaim(AppClaims.Permission, p))
                ? await next(ctx)
                : ApiProblem.Forbidden());
}
