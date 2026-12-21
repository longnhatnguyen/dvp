using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;

namespace DvpDashboard.Api.Modules.Reporting;

/// <summary>
/// Dashboard theo màn (kể cả Điều hành chế độ Định kỳ), KPI, báo cáo. Chỉ đọc số đã đồng bộ qua <c>Ingestion.Public</c>,
/// quyền qua <c>Identity.Public</c>.
/// </summary>
public static class ReportingModule
{
    public static IServiceCollection AddReportingModule(this IServiceCollection services)
    {
        // PortMetrics không là singleton: mỗi request tạo 1 bản trên số liệu đã nạp theo kỳ và quyền của người xem (DashboardService).
        services.AddSingleton<DashboardService>();
        return services;
    }

    public static RouteGroupBuilder MapReportingEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/meta", (DashboardService service, HttpContext http) => service.GetMetaAsync(http.RequestAborted))
            .RequireRateLimiting(RateLimits.Api);

        // Thứ tự kiểm tra theo contract mục 8: 401 → 403 must_change_password → 404 → 403 forbidden_tab → 400.
        // Endpoint chỉ kiểm màn và quyền xem màn, rồi gửi query; tham số kỳ (400) kiểm ở PeriodValidationBehavior.
        // year/index nhận dạng chuỗi để "year=abc" trả 400 sau bước kiểm quyền chứ không chặn trước nó.
        api.MapGet("/dashboard/{tab}", async (string tab, string? periodType, string? year, string? index, string? compare,
            string? date, string? from, string? to, HttpContext http, ISender sender, AuditLog audit) =>
        {
            var scope = AccessScope.From(http.User);
            if (DashboardQuery.For(tab, new PeriodRequest(periodType, year, index, compare, date, from, to), scope) is not { } query)
                return ApiProblem.NotFound($"Không có màn '{tab}'.");
            if (!scope.CanView(tab))
                return ApiProblem.Of(StatusCodes.Status403Forbidden, "forbidden_tab", "Bạn không có quyền xem màn này.");

            var result = await sender.Send(query, http.RequestAborted);
            if (result.Error is { } error)
                return ApiProblem.Validation(error.Field, error.Message);
            var dashboard = result.Dashboard!;

            // Xem số liệu lương hoặc tài chính đều để lại dấu vết (contract mục 8). Ghi ở endpoint, không trong handler:
            // query không có tác dụng phụ, còn nhật ký cần HttpContext (IP, người dùng).
            if (tab is "workforce" or "finance")
            {
                var range = tab == "finance" ? "toàn cảng"
                    : scope.Workforce == WorkforceScope.Own ? $"phòng {scope.DepartmentCode}" : "tất cả phòng ban";
                // Cùng người, cùng kỳ, cùng phạm vi chỉ ghi 1 dòng mỗi 10 phút: tải lại trang không làm ngập nhật ký.
                await audit.WriteViewAsync(http, $"view.{tab}", AuditLog.Actor(http),
                    $"{dashboard.Period.Label}, so với {char.ToLowerInvariant(dashboard.CompareLabel[0])}{dashboard.CompareLabel[1..]}, phạm vi {range}.");
            }
            return Results.Ok(dashboard);
        }).RequireRateLimiting(RateLimits.Api);
        return api;
    }
}
