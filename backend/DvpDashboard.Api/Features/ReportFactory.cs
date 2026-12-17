using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using DvpDashboard.Api.Kpi;

namespace DvpDashboard.Api.Features;

/// <summary>Ngữ cảnh dựng báo cáo cho 1 kỳ + chế độ so sánh + phạm vi quyền của người xem.</summary>
public sealed class ReportContext(PortMetrics metrics, Period period, bool yoy, AccessScope scope)
{
    private static readonly string[] MonthNames = Enumerable.Range(1, 12).Select(m => $"T{m}").ToArray();

    public PortMetrics Metrics => metrics;
    public AccessScope Scope => scope;
    public Period Period => period;
    public DateRange Range => period.Range;
    public bool Yoy => yoy;

    public IReadOnlyList<string> MonthLabels => MonthNames;

    public IReadOnlyList<DateRange> YearMonths { get; } =
        Enumerable.Range(1, 12).Select(m => DateRange.OfMonth(period.Year, m)).ToList();

    /// <summary>Các tháng (chỉ số 0-11) thuộc kỳ đang xem — để làm nổi trên biểu đồ theo tháng.</summary>
    public IReadOnlyList<int> Highlight =>
        Enumerable.Range(0, 12).Where(i => YearMonths[i].Start >= Range.Start && YearMonths[i].Start <= Range.End).ToList();

    public string CompareSeriesName(KpiDefinition def) => yoy ? $"Năm {period.Year - 1}" : def.TargetLabel;

    /// <summary>Số thực hiện của 1 tháng. Tháng chưa có số (sau ngày cuối của mock, hoặc chưa đồng bộ TOS) là null, không phải 0.</summary>
    public double? ActualOrNull(string code, DateRange month) => metrics.Value(code, month);
}

public static class ReportFactory
{
    /// <summary>Tên nhóm khi gom theo hãng tàu, cẩu, khu bãi, phòng ban. Khoá rỗng gom chung một nhóm thay vì làm vỡ ToDictionary.</summary>
    public static string Label(string? key) => string.IsNullOrWhiteSpace(key) ? "Không xác định" : key;

    /// <summary>Cột thực hiện theo tháng + đường so sánh (kế hoạch/chỉ tiêu hoặc cùng kỳ) — cùng 1 trục.</summary>
    public static ReportDto MonthlyCompare(ReportContext ctx, string id, string title, string code, string? subtitle = null)
    {
        var def = KpiRegistry.Get(code);
        var actual = ctx.YearMonths.Select(m => ctx.ActualOrNull(code, m)).ToList();
        var compare = ctx.YearMonths
            .Select(m => ctx.Yoy ? ctx.Metrics.Value(code, m.ShiftYears(-1)) : ctx.Metrics.Target(code, m))
            .ToList();

        return new ReportDto(
            id, title, subtitle ?? $"Theo tháng năm {ctx.Period.Year} · {def.Unit}", "bar-vs-line",
            def.Unit, def.Format, def.Decimals, ctx.MonthLabels,
            [new SeriesDto("Thực hiện", "actual", actual), new SeriesDto(ctx.CompareSeriesName(def), "compare", compare)],
            Highlight: ctx.Highlight, KpiCode: code);
    }

    /// <summary>Nhiều KPI cùng đơn vị theo tháng (một trục duy nhất).</summary>
    public static ReportDto MonthlyLines(ReportContext ctx, string id, string title, params string[] codes)
    {
        var first = KpiRegistry.Get(codes[0]);
        var series = codes
            .Select(c => new SeriesDto(KpiRegistry.Get(c).Name, "actual", ctx.YearMonths.Select(m => ctx.ActualOrNull(c, m)).ToList()))
            .ToList();
        return new ReportDto(
            id, title, $"Theo tháng năm {ctx.Period.Year} · {first.Unit}", "line",
            first.Unit, first.Format, first.Decimals, ctx.MonthLabels, series, Highlight: ctx.Highlight);
    }

    /// <summary>
    /// Cột chồng theo tháng — các thành phần của một tổng. Thành phần mock thường cộng ra 0 khi không có dòng nào, nên tháng sau
    /// ngày cuối của mock được bỏ trống ở đây. <paramref name="synced"/> = thành phần đọc số TOS, tự trả null cho tháng chưa đồng bộ.
    /// </summary>
    public static ReportDto MonthlyStacked(
        ReportContext ctx, string id, string title, string unit, string format, int decimals,
        IReadOnlyList<(string Name, Func<DateRange, double?> Value)> parts,
        string? kpiCode = null, bool synced = false)
    {
        var lastWithData = synced ? ctx.Metrics.ReportingEnd : ctx.Metrics.DataEnd;
        var series = parts
            .Select(p => new SeriesDto(p.Name, "part",
                ctx.YearMonths.Select(m => m.Start > lastWithData ? null : p.Value(m)).ToList()))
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
