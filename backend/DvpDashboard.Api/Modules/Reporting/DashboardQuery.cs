using System.Globalization;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Reporting.Features.Finance;
using DvpDashboard.Api.Modules.Reporting.Features.Operations;
using DvpDashboard.Api.Modules.Reporting.Features.Overview;
using DvpDashboard.Api.Modules.Reporting.Features.Roro;
using DvpDashboard.Api.Modules.Reporting.Features.Throughput;
using DvpDashboard.Api.Modules.Reporting.Features.Workforce;
using DvpDashboard.Api.Modules.Reporting.Kpi;
using DvpDashboard.Api.Modules.Reporting.Public;
using Mediator;

namespace DvpDashboard.Api.Modules.Reporting;

/// <summary>Tham số kỳ báo cáo đúng như nhận từ query string, chưa kiểm. Kiểm ở <see cref="PeriodValidationBehavior{TMessage, TResponse}"/>.</summary>
public sealed record PeriodRequest(
    string? PeriodType, string? Year, string? Index, string? Compare, string? Date = null, string? From = null, string? To = null)
{
    /// <summary>
    /// Kiểm và dựng kỳ theo thứ tự lỗi của contract mục 15.1: compare → periodType realtime/shift → kiểu year, index, date, from, to → kỳ
    /// → compare=prev với lũy kế. Thuần và rẻ: behavior kiểm một lần, handler gọi lại để lấy kỳ đã dựng.
    /// </summary>
    public PeriodResolution Resolve(DashboardService dashboards)
    {
        // "plan" vẫn nhận để giao diện cũ không vỡ, nhưng xử lý như "yoy": chưa có kế hoạch (contract v1.7 mục 15.2).
        if (Compare is not (null or "plan" or "yoy" or "prev"))
            return PeriodResolution.Invalid("compare", "Chế độ so sánh phải là 'prev' (kỳ trước) hoặc 'yoy' (cùng kỳ năm trước).");
        if (PeriodType is "realtime" or "shift")
            return PeriodResolution.Invalid("periodType",
                "Kỳ realtime và theo ca đang phát triển: số TOS đồng bộ theo ngày, chưa có ca.");
        if (!TryParseOptionalInt(Year, out var year))
            return PeriodResolution.Invalid("year", "Năm không hợp lệ.");
        if (!TryParseOptionalInt(Index, out var index))
            return PeriodResolution.Invalid("index", "Kỳ không hợp lệ.");
        if (!TryParseOptionalDate(Date, out var date))
            return PeriodResolution.Invalid("date", "Ngày không hợp lệ, phải có dạng yyyy-MM-dd.");
        if (!TryParseOptionalDate(From, out var from))
            return PeriodResolution.Invalid("from", "Ngày bắt đầu không hợp lệ, phải có dạng yyyy-MM-dd.");
        if (!TryParseOptionalDate(To, out var to))
            return PeriodResolution.Invalid("to", "Ngày kết thúc không hợp lệ, phải có dạng yyyy-MM-dd.");

        var resolved = dashboards.ResolvePeriod(PeriodType, year, index, date, from, to);
        if (resolved.Period is not { } period) return resolved;

        var mode = Compare == "prev" ? CompareMode.Prev : CompareMode.Yoy;
        if (!Comparison.Supports(period.Type, mode))
            return PeriodResolution.Invalid("compare", "Lũy kế năm chỉ so được với cùng kỳ năm trước.");
        return new PeriodResolution(period, null, mode);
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

    private static bool TryParseOptionalDate(string? raw, out DateOnly? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(raw)) return true;
        if (!DateOnly.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) return false;
        value = parsed;
        return true;
    }
}

public sealed record ValidationError(string Field, string Message);

/// <summary>Kỳ đã dựng cùng chế độ so sánh, hoặc lỗi của đúng 1 trường.</summary>
public sealed record PeriodResolution(Period? Period, ValidationError? Error, CompareMode Compare = CompareMode.Yoy)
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
        "roro" => new GetRoroQuery(period, scope),
        "operations" => new GetOperationsQuery(period, scope),
        "workforce" => new GetWorkforceQuery(period, scope),
        "finance" => new GetFinanceQuery(period, scope),
        "opc_period" => new Features.OpsPeriod.GetOpcPeriodQuery(period, scope),
        "opr_period" => new Features.OpsPeriod.GetOprPeriodQuery(period, scope),
        _ => null,
    };
}
