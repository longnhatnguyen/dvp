using Microsoft.AspNetCore.HttpLogging;

namespace DvpDashboard.Api.Modules.Shared;

/// <summary>Hạ tầng HTTP chung mọi module: định dạng lỗi, access log, chống lưu cache. Không phụ thuộc module nào.</summary>
public static class SharedModule
{
    public static IServiceCollection AddSharedModule(this IServiceCollection services)
    {
        // Mọi lỗi có "code" và "title" tiếng Việt, kể cả lỗi do framework sinh (contract mục 1).
        services.AddProblemDetails(o => o.CustomizeProblemDetails = ApiProblem.Customize);
        // Tham số sai kiểu (year=abc, year=1&year=2) → 400 ở mọi môi trường. Mặc định Development ném exception → 500.
        services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = false);
        services.Configure<ExceptionHandlerOptions>(o =>
            o.StatusCodeSelector = ex => ex is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError);
        // Access log tối thiểu, không ghi query và body.
        services.AddHttpLogging(o =>
        {
            o.LoggingFields = HttpLoggingFields.RequestMethod | HttpLoggingFields.RequestPath
                | HttpLoggingFields.ResponseStatusCode | HttpLoggingFields.Duration;
            o.CombineLogs = true;
        });
        return services;
    }

    /// <summary>Middleware đầu chuỗi. Gọi trước <c>UseIdentityModule</c>.</summary>
    public static WebApplication UseSharedModule(this WebApplication app)
    {
        app.UseHttpLogging();
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        // Số liệu sẽ khác nhau theo quyền từng người, nên không cho trình duyệt hay proxy lưu lại.
        // Không dùng OutputCache: khoá cache theo URL làm lộ dữ liệu giữa người dùng (xem plans/261216-2007-auth-rbac).
        app.Use((context, next) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return next(context);
        });
        return app;
    }
}
