using System.Globalization;
using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using DvpDashboard.Api.Features.Finance;
using DvpDashboard.Api.Features.Operations;
using DvpDashboard.Api.Features.Overview;
using DvpDashboard.Api.Features.Throughput;
using DvpDashboard.Api.Features.Workforce;
using DvpDashboard.Api.Kpi;
using Mediator;

namespace DvpDashboard.Api.Features;

/// <summary>Tham số kỳ báo cáo đúng như nhận từ query string, chưa kiểm. Kiểm ở <see cref="PeriodValidationBehavior{TMessage, TResponse}"/>.</summary>
public sealed record PeriodRequest(string? PeriodType, string? Year, string? Index, string? Compare)
{
    /// <summary>
    /// Kiểm và dựng kỳ theo thứ tự lỗi của contract mục 8: compare → year (kiểu) → index (kiểu) → kỳ (periodType/year/index).
    /// Thuần và rẻ: behavior kiểm một lần, handler gọi lại để lấy kỳ đã dựng.
    /// </summary>
    public PeriodResolution Resolve(DashboardService dashboards)
    {
        // "plan" vẫn nhận để giao diện cũ không vỡ, nhưng xử lý như "yoy": TOS không có kế hoạch (contract v1.6 mục 8).
        if (Compare is not (null or "plan" or "yoy"))
            return PeriodResolution.Invalid("compare", "Chế độ so sánh phải là 'yoy' (hoặc 'plan', được xử lý như 'yoy').");
        if (!TryParseOptionalInt(Year, out var year))
            return PeriodResolution.Invalid("year", "Năm không hợp lệ.");
        if (!TryParseOptionalInt(Index, out var index))
            return PeriodResolution.Invalid("index", "Kỳ không hợp lệ.");

        var period = dashboards.ResolvePeriod(PeriodType, year, index);
        if (period is null)
        {
            var field = PeriodType is not (null or "month" or "quarter" or "year") ? "periodType"
                : year is { } y && !dashboards.HasYear(y) ? "year"
                : "index";
            return PeriodResolution.Invalid(field, "Kỳ báo cáo không hợp lệ hoặc nằm ngoài phạm vi dữ liệu.");
        }
        return new PeriodResolution(period, null);
    }

    // Tham số số nguyên tuỳ chọn: thiếu hoặc rỗng là null; sai kiểu hoặc lặp (year=1&year=2 → "1,2") là lỗi.
    private static bool TryParseOptionalInt(string? raw, out int? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(raw)) return true;
        if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)) return false;
        value = parsed;
        return true;
    }
}

public sealed record ValidationError(string Field, string Message);

/// <summary>Kỳ đã dựng, hoặc lỗi của đúng 1 trường.</summary>
public sealed record PeriodResolution(Period? Period, ValidationError? Error)
{
    public static PeriodResolution Invalid(string field, string message) => new(null, new ValidationError(field, message));
}

/// <summary>Query có tham số kỳ báo cáo cần kiểm trước khi tới handler.</summary>
public interface IPeriodQuery
{
    PeriodRequest Period { get; }
}

/// <summary>Kết quả tạo được từ lỗi kiểm tra, để behavior kiểm tra trả lỗi mà không ném exception.</summary>
public interface IValidatedResult<TSelf> where TSelf : IValidatedResult<TSelf>
{
    static abstract TSelf Invalid(ValidationError error);
}

/// <summary>Một màn số liệu, hoặc lỗi 400 của tham số kỳ. Lỗi dự đoán trước được nên trả kết quả, không ném.</summary>
public sealed record DashboardResult(DashboardDto? Dashboard, ValidationError? Error) : IValidatedResult<DashboardResult>
{
    public static DashboardResult Ok(DashboardDto dashboard) => new(dashboard, null);
    public static DashboardResult Invalid(ValidationError error) => new(null, error);
}

/// <summary>Query đọc 1 màn số liệu cho 1 người xem. Mỗi màn có 1 query và 1 handler riêng (Features/&lt;Màn&gt;/).</summary>
public abstract record DashboardQuery(PeriodRequest Period, AccessScope Scope) : IQuery<DashboardResult>, IPeriodQuery
{
    public abstract string Tab { get; }

    /// <summary>Query của màn <paramref name="tab"/>, hoặc null nếu không có màn đó.</summary>
    public static DashboardQuery? For(string tab, PeriodRequest period, AccessScope scope) => tab switch
    {
        "overview" => new GetOverviewQuery(period, scope),
        "throughput" => new GetThroughputQuery(period, scope),
        "operations" => new GetOperationsQuery(period, scope),
        "workforce" => new GetWorkforceQuery(period, scope),
        "finance" => new GetFinanceQuery(period, scope),
        _ => null,
    };
}
