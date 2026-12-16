using DvpDashboard.Api.Contracts;
using DvpDashboard.Api.Kpi;

namespace DvpDashboard.Api.Features;

public sealed class DashboardService(PortMetrics metrics)
{
    /// <summary>Ngưỡng quá tải của khu bãi (% sức chứa), cùng giá trị với đường ngưỡng trên biểu đồ op_yard.</summary>
    private const double YardCriticalPct = 85;

    private static readonly Dictionary<string, (string[] Kpis, Func<ReportContext, IReadOnlyList<ReportDto>> Reports)> Tabs = new()
    {
        ["overview"] = (["teu", "vessel_calls", "gcr", "port_stay", "revenue", "profit", "payroll", "teu_per_worker"], TabReports.Overview),
        ["throughput"] = (["teu", "vessel_calls", "boxes", "teu_per_call", "empty_ratio"], TabReports.Throughput),
        ["operations"] = (["gcr", "bph", "port_stay", "berth_occupancy", "yard_occupancy", "dwell_time", "truck_turnaround", "equipment_availability"], TabReports.Operations),
        ["workforce"] = (["headcount", "payroll", "avg_income", "payroll_per_teu", "teu_per_worker", "overtime_hours"], TabReports.Workforce),
        ["finance"] = (["revenue", "cost", "profit", "margin", "revenue_per_teu", "cost_per_teu"], TabReports.Finance),
    };

    /// <summary>Tab chi tiết chứa KPI — dùng làm đích khi bấm vào ô KPI/cảnh báo ở Tổng quan.</summary>
    private static readonly Dictionary<string, string> HomeTab = Tabs
        .Where(t => t.Key != "overview")
        .SelectMany(t => t.Value.Kpis.Select(k => (k, t.Key)))
        .GroupBy(x => x.k)
        .ToDictionary(g => g.Key, g => g.First().Key);

    public static bool IsTab(string tab) => Tabs.ContainsKey(tab);

    public MetaDto GetMeta()
    {
        var end = metrics.Data.DataEnd;
        var period = Period.Resolve(PeriodType.Month, end.Year, end.Month, metrics.Data.DataStart, end)!;
        return new MetaDto(Iso(metrics.Data.DataStart), Iso(end), ToDto(period), Simulated: true);
    }

    public Period? ResolvePeriod(string? type, int? year, int? index)
    {
        var end = metrics.Data.DataEnd;
        var periodType = type switch
        {
            null or "month" => PeriodType.Month,
            "quarter" => PeriodType.Quarter,
            "year" => PeriodType.Year,
            _ => (PeriodType?)null,
        };
        if (periodType is null) return null;

        var defaultIndex = periodType switch
        {
            PeriodType.Month => end.Month,
            PeriodType.Quarter => (end.Month - 1) / 3 + 1,
            _ => 1,
        };
        return Period.Resolve(periodType.Value, year ?? end.Year, index ?? defaultIndex, metrics.Data.DataStart, end);
    }

    public DashboardDto Build(string tab, Period period, bool yoy)
    {
        var ctx = new ReportContext(metrics, period, yoy);
        var (kpiCodes, reports) = Tabs[tab];
        return new DashboardDto(
            tab,
            ToDto(period),
            yoy ? "yoy" : "plan",
            yoy ? $"Cùng kỳ {period.Year - 1}" : "Kế hoạch",
            Iso(metrics.Data.DataEnd),
            Simulated: true,
            kpiCodes.Select(c => Kpi(c, period)).ToList(),
            reports(ctx),
            tab == "overview" ? Alerts(period) : []);
    }

    private KpiValueDto Kpi(string code, Period period)
    {
        var def = KpiRegistry.Get(code);
        var value = metrics.Value(code, period.Range);
        var target = metrics.Target(code, period.Range);
        var previousRange = period.Range.ShiftYears(-1);
        var previous = previousRange.Start >= metrics.Data.DataStart ? metrics.Value(code, previousRange) : null;

        // Xu hướng 12 tháng gần nhất, kết thúc ở tháng cuối của kỳ.
        var lastMonth = new DateOnly(period.Range.End.Year, period.Range.End.Month, 1);
        var months = Enumerable.Range(0, 12).Select(i => lastMonth.AddMonths(i - 11)).ToList();
        var sparkline = months
            .Select(m => m < metrics.Data.DataStart ? null : metrics.Value(code, DateRange.OfMonth(m.Year, m.Month)))
            .ToList();

        return new KpiValueDto(
            code, def.Name, def.Unit, def.Format, def.Decimals, def.Direction.ToString(),
            Round(value), Round(target), def.TargetLabel, Round(previous),
            KpiRegistry.Status(def, value, target),
            sparkline.Select(Round).ToList(),
            months.Select(m => $"T{m.Month}/{m:yy}").ToList(),
            def.Formula,
            HomeTab.GetValueOrDefault(code, "overview"));
    }

    /// <summary>
    /// Danh sách "Cần chú ý": KPI lệch mục tiêu, cộng các đối tượng vượt ngưỡng (khu bãi, cẩu).
    /// Trả về đủ mọi mục, mục nghiêm trọng trước, rồi tới mục lệch nhiều (theo % so với mục tiêu hoặc ngưỡng).
    /// Frontend tự thu gọn danh sách, không cắt bớt ở đây.
    /// </summary>
    private List<AlertDto> Alerts(Period period)
    {
        var alerts = new List<(AlertDto Alert, double Weight)>();

        foreach (var def in KpiRegistry.All)
        {
            var value = metrics.Value(def.Code, period.Range);
            var target = metrics.Target(def.Code, period.Range);
            var status = KpiRegistry.Status(def, value, target);
            if (status is not ("warning" or "critical")) continue;

            var gap = PortMetrics.Div(value!.Value - target!.Value, Math.Abs(target.Value)) * 100;
            var gapText = gap is null ? "" : $" ({ValueFormat.SignedPercent(gap.Value)})";
            var detail = $"{ValueFormat.Format(def, value.Value)} · {def.TargetLabel.ToLowerInvariant()} {ValueFormat.Format(def, target.Value)}{gapText}";
            alerts.Add((new AlertDto(status, def.Name, detail, HomeTab.GetValueOrDefault(def.Code, "overview")), Math.Abs(gap ?? 0)));
        }

        foreach (var block in metrics.Yard(period.Range).GroupBy(y => ReportFactory.Label(y.Block)))
        {
            if (PortMetrics.Pct(block.Sum(y => y.UsedTeu), block.Sum(y => y.CapacityTeu)) is not { } occupancy || occupancy <= YardCriticalPct)
                continue;
            // Trọng số tính bằng % vượt ngưỡng, cùng thang với % lệch mục tiêu của KPI.
            // Nếu lấy % chiếm dụng (~88) làm trọng số thì ô bãi luôn đè lên mọi KPI.
            alerts.Add((new AlertDto("critical", $"{block.Key} quá tải",
                $"Chiếm dụng {ValueFormat.Number(occupancy, 1)}% · ngưỡng {YardCriticalPct:0}%", "operations"),
                (occupancy - YardCriticalPct) / YardCriticalPct * 100));
        }

        var gcrTarget = KpiRegistry.Get("gcr").FixedTarget!.Value;
        foreach (var crane in metrics.Shifts(period.Range).GroupBy(s => ReportFactory.Label(s.Crane)))
        {
            if (PortMetrics.Div(crane.Sum(s => s.Moves), crane.Sum(s => s.Hours)) is not { } gcr || gcr >= gcrTarget * 0.9)
                continue;
            alerts.Add((new AlertDto("warning", $"Cẩu {crane.Key} năng suất thấp",
                $"{ValueFormat.Number(gcr, 1)} moves/giờ · chỉ tiêu {gcrTarget:0}", "operations"), (gcrTarget - gcr) / gcrTarget * 100));
        }

        return alerts
            .OrderBy(a => a.Alert.Severity == "critical" ? 0 : 1)
            .ThenByDescending(a => a.Weight)
            .Select(a => a.Alert)
            .ToList();
    }

    private static PeriodDto ToDto(Period p) =>
        new(p.Type.ToString().ToLowerInvariant(), p.Year, p.Index, p.Label, Iso(p.Range.Start), Iso(p.Range.End), p.Partial);

    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd");

    private static double? Round(double? v) => v is null ? null : Math.Round(v.Value, 4);
}
