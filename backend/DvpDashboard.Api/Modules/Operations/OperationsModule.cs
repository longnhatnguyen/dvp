using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Shared;

namespace DvpDashboard.Api.Modules.Operations;

/// <summary>
/// Điều hành chế độ Hiện tại (<c>/live</c>, bộ nhớ tạm) và kế hoạch/định mức nhập tay (<c>/targets</c>, <c>port.OpsTargets</c>).
/// Chế độ Định kỳ đi chung đường <c>/dashboard</c> nên thuộc Reporting.
/// </summary>
public static class OperationsModule
{
    public static IServiceCollection AddOperationsModule(this IServiceCollection services)
    {
        services.AddSingleton<LiveService>();
        return services;
    }

    public static RouteGroupBuilder MapOperationsEndpoints(this RouteGroupBuilder api)
    {
        // Điều hành, chế độ Hiện tại (contract v1.19 mục 20.4): kiểm như /dashboard, không có tham số kỳ, không ghi nhật ký lần xem.
        api.MapGet("/live/{tab}", async (string tab, HttpContext http, LiveService live) =>
        {
            var scope = AccessScope.From(http.User);
            if (!LiveService.Tabs.Contains(tab))
                return ApiProblem.NotFound($"Không có màn '{tab}'.");
            if (!scope.CanView(tab))
                return ApiProblem.Of(StatusCodes.Status403Forbidden, "forbidden_tab", "Bạn không có quyền xem màn này.");
            return Results.Ok(await live.BuildAsync(tab, scope, http.RequestAborted));
        }).RequireRateLimiting(RateLimits.Api);
        // Kế hoạch và định mức nhập tay (contract v1.19 mục 20.5), cần data.targets.
        api.MapTargetsEndpoints();
        return api;
    }
}
