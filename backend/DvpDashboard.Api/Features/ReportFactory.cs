using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using DvpDashboard.Api.Kpi;

namespace DvpDashboard.Api.Features;

/// <summary>Ngữ cảnh dựng báo cáo cho 1 kỳ + phạm vi quyền của người xem. So sánh luôn là cùng kỳ năm trước (contract v1.6).</summary>
public sealed class ReportContext(PortMetrics metrics, Period period, AccessScope scope)
{
    private static readonly string[] MonthNames = Enumerable.Range(1, 12).Select(m => $"T{m}").ToArray();

    public PortMetrics Metrics => metrics;
    public AccessScope Scope => scope;
    public Period Period => period;
    public DateRange Range => period.Range;

    public IReadOnlyList<string> MonthLabels => MonthNames;

    public IReadOnlyList<DateRange> YearMonths { get; } =
        Enumerable.Range(1, 12).Select(m => DateRange.OfMonth(period.Year, m)).ToList();

    /// <summary>Các tháng (chỉ số 0-11) thuộc kỳ đang xem — để làm nổi trên biểu đồ theo tháng.</summary>
    public IReadOnlyList<int> Highlight =>
        Enumerable.Range(0, 12).Where(i => YearMonths[i].Start >= Range.Start && YearMonths[i].Start <= Range.End).ToList();

    public string CompareSeriesName => $"Năm {period.Year - 1}";

    /// <summary>Số thực hiện của 1 tháng. Tháng chưa có số (chưa đồng bộ đủ, hoặc sau ngày cuối đã đồng bộ) là null, không phải 0.</summary>
    public double? ActualOrNull(string code, DateRange month) => metrics.Value(code, month);
}

public static class ReportFactory
{
    /// <summary>Tên nhóm khi gom theo hãng tàu, cẩu, khu bãi, phòng ban. Khoá rỗng gom chung một nhóm thay vì làm vỡ ToDictionary.</summary>
    public static string Label(string? key) => string.IsNullOrWhiteSpace(key) ? "Không xác định" : key;

    /// <summary>Cột thực hiện theo tháng + đường cùng kỳ năm trước — cùng 1 trục.</summary>
    public static ReportDto MonthlyCompare(ReportContext ctx, string id, string title, string code, string? subtitle = null)
    {
        var def = KpiRegistry.Get(code);
        var actual = ctx.YearMonths.Select(m => ctx.ActualOrNull(code, m)).ToList();
        var compare = ctx.YearMonths
            .Select(m => m.ShiftYears(-1) is var previous && previous.Start >= ctx.Metrics.DataStart ? ctx.Metrics.Value(code, previous) : null)
            .ToList();

        return new ReportDto(
            id, title, subtitle ?? $"Theo tháng năm {ctx.Period.Year} · {def.Unit}", "bar-vs-line",
            def.Unit, def.Format, def.Decimals, ctx.MonthLabels,
            [new SeriesDto("Thực hiện", "actual", actual), new SeriesDto(ctx.CompareSeriesName, "compare", compare)],
            Highlight: ctx.Highlight, KpiCode: code);
    }

    /// <summary>
    /// Cột chồng theo tháng — các thành phần của một tổng. Tháng chưa phủ đồng bộ (<see cref="PortMetrics.Covers"/>) để trống,
    /// không phải 0: thành phần cộng từ danh sách rỗng ra 0 nên phải chặn ở đây.
    /// </summary>
    public static ReportDto MonthlyStacked(
        ReportContext ctx, string id, string title, string unit, string format, int decimals,
        IReadOnlyList<(string Name, Func<DateRange, double?> Value)> parts,
        string? kpiCode = null)
    {
        var series = parts
            .Select(p => new SeriesDto(p.Name, "part",
                ctx.YearMonths.Select(m => ctx.Metrics.Covers(m) ? p.Value(m) : null).ToList()))
            .ToList();
        return new ReportDto(
            id, title, $"Theo tháng năm {ctx.Period.Year} · {unit}", "stacked-bar",
            unit, format, decimals, ctx.MonthLabels, series, Highlight: ctx.Highlight, KpiCode: kpiCode);
    }

    /// <summary>Thanh ngang xếp hạng (hoặc giữ thứ tự cố định) cho 1 thước đo, kèm cột phụ chỉ hiện ở bảng.</summary>
    public static ReportDto Ranked(
        string id, string title, string subtitle, string unit, string format, int decimals,
        IReadOnlyList<(string Name, double Value)> items,
        bool sortDescending = true,
        IReadOnlyList<ThresholdDto>? thresholds = null,
        IReadOnlyList<(string Name, string Unit, string Format, int Decimals, Func<string, double?> Value)>? tableColumns = null,
        bool withShare = false,
        string? kpiCode = null)
    {
        var ordered = sortDescending ? items.OrderByDescending(i => i.Value).ToList() : items.ToList();
        var names = ordered.Select(i => i.Name).ToList();
        var series = new List<SeriesDto> { new("Giá trị", "actual", ordered.Select(i => (double?)i.Value).ToList()) };

        if (withShare)
        {
            var total = ordered.Sum(i => i.Value);
            series.Add(new SeriesDto("Tỷ trọng", "table",
                ordered.Select(i => total == 0 ? (double?)null : i.Value / total * 100).ToList(), "%", KpiRegistry.Percent, 1));
        }

        foreach (var col in tableColumns ?? [])
            series.Add(new SeriesDto(col.Name, "table", names.Select(col.Value).ToList(), col.Unit, col.Format, col.Decimals));

        return new ReportDto(id, title, subtitle, "hbar", unit, format, decimals, names, series, Thresholds: thresholds, KpiCode: kpiCode);
    }
}
