using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Reporting.Kpi;
using DvpDashboard.Api.Modules.Shared;

namespace DvpDashboard.Api.Modules.Reporting.Public;

/// <summary>Ngữ cảnh dựng báo cáo cho 1 kỳ, kỳ so sánh, trục biểu đồ và phạm vi quyền của người xem (contract v1.7 mục 15).</summary>
public sealed class ReportContext(PortMetrics metrics, Period period, Comparison comparison, ReportAxis axis, AccessScope scope)
{
    public PortMetrics Metrics => metrics;
    public AccessScope Scope => scope;
    public Period Period => period;
    public Comparison Comparison => comparison;
    public ReportAxis Axis => axis;

    /// <summary>Khoảng của kỳ kèm cách gom (kỳ ghi nhận hay ngày tác nghiệp).</summary>
    public Slice Slice => period.Slice;

    /// <summary>1 ô của trục, cùng cách gom với kỳ.</summary>
    public Slice Cell(DateRange r) => new(r, axis.Basis);
}

/// <summary>1 ô của biểu đồ theo thời gian và ô tương ứng ở đường so sánh.</summary>
public sealed record AxisCell(string Label, DateRange Range, DateRange Compare);

/// <summary>
/// Trục của biểu đồ theo thời gian (contract v1.7 mục 15.4). Kỳ tháng/quý/năm/lũy kế: 12 tháng của năm, đường so sánh là năm trước.
/// Kỳ ngày: các ngày của tháng chứa ngày đó, so với năm trước. Tuần, tuỳ chọn ≤ 62 ngày: từng ngày của kỳ; tuỳ chọn dài hơn: từng
/// tháng cắt theo kỳ; hai loại này so với ô tương ứng của kỳ so sánh.
/// </summary>
public sealed record ReportAxis(
    string Granularity, Basis Basis, IReadOnlyList<AxisCell> Cells, IReadOnlyList<int> Highlight, string CompareName, string Subtitle)
{
    /// <summary>Tuỳ chọn dài hơn mức này thì trục theo tháng: 62 ngày là 2 tháng, quá nữa biểu đồ cột theo ngày không đọc được.</summary>
    public const int MaxDailyCells = 62;

    public IReadOnlyList<string> Labels => Cells.Select(c => c.Label).ToList();

    /// <param name="reportingEnd">Ngày cuối đã đồng bộ. Ô tháng chứa ngày này bị cắt tại đó, cả ô so sánh: tháng đang chạy so với cùng số ngày
    /// năm trước, không với trọn tháng (hồi quy 17/12/2026: 01–17/12/2026 so với trọn 12/2025 ra −37,2%).</param>
    public static ReportAxis For(Period period, Comparison comparison, DateOnly reportingEnd)
    {
        var range = period.Range;
        static DateRange LastYear(DateRange r) => r.ShiftYears(-1);
        switch (period.Type)
        {
            case PeriodType.Day:
            {
                var month = DateRange.OfMonth(range.Start.Year, range.Start.Month);
                var cells = month.EachDay().Select(d => Cell(DateRange.Fmt(d, "dd/MM"), new DateRange(d, d), LastYear)).ToList();
                return new ReportAxis("day", period.Basis, cells, [range.Start.Day - 1], $"Năm {range.Start.Year - 1}",
                    $"Theo ngày tháng {range.Start.Month}/{range.Start.Year}");
            }
            case PeriodType.Week or PeriodType.Custom when range.Days <= MaxDailyCells:
            {
                var cells = range.EachDay().Select(d => Cell(DateRange.Fmt(d, "dd/MM"), new DateRange(d, d), comparison.Shift)).ToList();
                return new ReportAxis("day", period.Basis, cells, All(cells), comparison.Label, $"Theo ngày {range.Text}");
            }
            case PeriodType.Custom:
            {
                var cells = range.MonthStarts()
                    .Select(m => new DateRange(m < range.Start ? range.Start : m, Min(m.AddMonths(1).AddDays(-1), range.End)))
                    .Select(r => Cell($"T{r.Start.Month}/{DateRange.Fmt(r.Start, "yy")}", r, comparison.Shift))
                    .ToList();
                return new ReportAxis("month", period.Basis, cells, All(cells), comparison.Label, $"Theo tháng {range.Text}");
            }
            default:
            {
                var cells = Enumerable.Range(1, 12)
                    .Select(m => DateRange.OfMonth(period.Year, m))
                    .Select(r => r.Contains(reportingEnd) ? r with { End = reportingEnd } : r)
                    .Select(r => Cell($"T{r.Start.Month}", r, LastYear))
                    .ToList();
                var highlight = Enumerable.Range(0, 12).Where(i => cells[i].Range.Start >= range.Start && cells[i].Range.Start <= range.End).ToList();
                return new ReportAxis("month", Basis.Recording, cells, highlight, $"Năm {period.Year - 1}", $"Theo tháng năm {period.Year}");
            }
        }
    }

    private static AxisCell Cell(string label, DateRange r, Func<DateRange, DateRange> compare) => new(label, r, compare(r));

    private static IReadOnlyList<int> All(IReadOnlyList<AxisCell> cells) => Enumerable.Range(0, cells.Count).ToList();

    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;
}

public static class ReportFactory
{
    /// <summary>Tên nhóm khi gom theo hãng tàu, cẩu, khu bãi, phòng ban. Khoá rỗng gom chung một nhóm thay vì làm vỡ ToDictionary.</summary>
    public static string Label(string? key) => string.IsNullOrWhiteSpace(key) ? "Không xác định" : key;

    /// <summary>
    /// Cột thực hiện theo thời gian + đường so sánh — cùng 1 trục (<see cref="ReportAxis"/>). Ô chưa có số (chưa đồng bộ đủ, sau ngày
    /// cuối đã đồng bộ, hoặc ô so sánh trước ngày đầu dữ liệu) là null, không phải 0.
    /// </summary>
    public static ReportDto MonthlyCompare(ReportContext ctx, string id, string title, string code)
    {
        var def = KpiRegistry.Get(code);
        var axis = ctx.Axis;
        var actual = axis.Cells.Select(c => ctx.Metrics.Value(code, ctx.Cell(c.Range))).ToList();
        var compare = axis.Cells
            .Select(c => c.Compare.Start >= ctx.Metrics.DataStart ? ctx.Metrics.Value(code, ctx.Cell(c.Compare)) : null)
            .ToList();

        return new ReportDto(
            id, title, $"{axis.Subtitle} · {def.Unit}", "bar-vs-line",
            def.Unit, def.Format, def.Decimals, axis.Labels,
            [new SeriesDto("Thực hiện", "actual", actual), new SeriesDto(axis.CompareName, "compare", compare)],
            Highlight: axis.Highlight, KpiCode: code);
    }

    /// <summary>
    /// Cột chồng theo thời gian (<see cref="ReportAxis"/>) — các thành phần của một tổng. Tháng chưa phủ đồng bộ (<see cref="PortMetrics.Covers"/>) để trống,
    /// không phải 0: thành phần cộng từ danh sách rỗng ra 0 nên phải chặn ở đây.
    /// </summary>
    public static ReportDto MonthlyStacked(
        ReportContext ctx, string id, string title, string unit, string format, int decimals,
        IReadOnlyList<(string Name, Func<Slice, double?> Value)> parts,
        string? kpiCode = null)
    {
        var axis = ctx.Axis;
        var series = parts
            .Select(p => new SeriesDto(p.Name, "part",
                axis.Cells.Select(c => ctx.Metrics.Covers(c.Range) ? p.Value(ctx.Cell(c.Range)) : null).ToList()))
            .ToList();
        return new ReportDto(
            id, title, $"{axis.Subtitle} · {unit}", "stacked-bar",
            unit, format, decimals, axis.Labels, series, Highlight: axis.Highlight, KpiCode: kpiCode);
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
