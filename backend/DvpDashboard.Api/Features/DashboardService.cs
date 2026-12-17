using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using DvpDashboard.Api.Data;
using DvpDashboard.Api.Kpi;

namespace DvpDashboard.Api.Features;

public sealed class DashboardService(IPortDataSource data)
{
    /// <summary>Ngưỡng quá tải của khu bãi (% sức chứa), cùng giá trị với đường ngưỡng trên biểu đồ op_yard.</summary>
    private const double YardCriticalPct = 85;

    /// <summary>KPI trộn lương của 1 phòng với sản lượng toàn cảng: vô nghĩa và bị bỏ khi chỉ xem phòng mình.</summary>
    private static readonly HashSet<string> HiddenForOwnScope = ["payroll_per_teu", "teu_per_worker"];

    /// <summary>
    /// KPI, báo cáo và nhóm số liệu cần nạp của từng màn. Thêm KPI/báo cáo dùng nhóm số liệu mới thì thêm nhóm đó vào đây,
    /// thiếu thì <see cref="PortSnapshot"/> ném lỗi ngay ở test. Tổng quan nạp tất cả vì cảnh báo xét mọi KPI người xem thấy.
    /// </summary>
    private static readonly Dictionary<string, (string[] Kpis, PortFactKinds Needs, Func<ReportContext, IReadOnlyList<ReportDto>> Reports)> Tabs = new()
    {
        ["overview"] = (["teu", "vessel_calls", "gcr", "port_stay", "revenue", "profit", "payroll", "teu_per_worker"],
            PortFactKinds.All, TabReports.Overview),
        ["throughput"] = (["teu", "vessel_calls", "boxes", "teu_per_call", "empty_ratio"],
            PortFactKinds.Calls | PortFactKinds.Plans, TabReports.Throughput),
        ["operations"] = (["gcr", "bph", "port_stay", "berth_occupancy", "yard_occupancy", "dwell_time", "truck_turnaround", "equipment_availability"],
            PortFactKinds.Calls | PortFactKinds.Shifts | PortFactKinds.Yard | PortFactKinds.Gates | PortFactKinds.Equipment, TabReports.Operations),
        ["workforce"] = (["headcount", "payroll", "avg_income", "payroll_per_teu", "teu_per_worker", "overtime_hours"],
            PortFactKinds.Workforce | PortFactKinds.Calls | PortFactKinds.Plans, TabReports.Workforce),
        ["finance"] = (["revenue", "cost", "profit", "margin", "revenue_per_teu", "cost_per_teu"],
            PortFactKinds.Finance | PortFactKinds.Calls | PortFactKinds.Plans, TabReports.Finance),
    };

    /// <summary>
    /// Tab chi tiết chứa KPI — dùng làm đích khi bấm vào ô KPI/cảnh báo ở Tổng quan,
    /// và là "màn gốc" quyết định ai được thấy KPI đó.
    /// </summary>
    private static readonly Dictionary<string, string> HomeTab = Tabs
        .Where(t => t.Key != "overview")
        .SelectMany(t => t.Value.Kpis.Select(k => (k, t.Key)))
        .GroupBy(x => x.k)
        .ToDictionary(g => g.Key, g => g.First().Key);

    public static bool IsTab(string tab) => Tabs.ContainsKey(tab);

    public bool HasYear(int year) => year >= data.DataStart.Year && year <= data.DataEnd.Year;

    public MetaDto GetMeta()
    {
        var end = data.DataEnd;
        var period = Period.Resolve(PeriodType.Month, end.Year, end.Month, data.DataStart, end)!;
        return new MetaDto(Iso(data.DataStart), Iso(end), ToDto(period), Simulated: true);
    }

    public Period? ResolvePeriod(string? type, int? year, int? index)
    {
        var end = data.DataEnd;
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
        return Period.Resolve(periodType.Value, year ?? end.Year, index ?? defaultIndex, data.DataStart, end);
    }

    /// <summary>
    /// Dựng 1 màn cho 1 người xem. Mọi lọc theo quyền (contract mục 8) nằm ở đây và trong <see cref="TabReports"/>,
    /// trước khi tính: KPI, báo cáo, cảnh báo người xem không được thấy thì không tính.
    /// Số lương đọc từ nguồn đã lọc theo phòng trong truy vấn, rồi đi qua <see cref="PortMetrics.Workforce"/>.
    /// </summary>
    public async Task<DashboardDto> BuildAsync(string tab, Period period, bool yoy, AccessScope scope, CancellationToken ct)
    {
        var (kpiCodes, needs, reports) = Tabs[tab];
        var snapshot = await PortSnapshot.LoadAsync(data, PortSnapshot.WindowFor(period), needs, scope, ct);
        var metrics = new PortMetrics(snapshot, scope);
        var ctx = new ReportContext(metrics, period, yoy, scope);
        var kpis = kpiCodes.Where(c => IsKpiVisible(c, scope)).Select(c => Kpi(metrics, c, period)).ToList();
        return new DashboardDto(
            tab,
            ToDto(period),
            yoy ? "yoy" : "plan",
            yoy ? $"Cùng kỳ {period.Year - 1}" : "Kế hoạch",
            Iso(data.DataEnd),
            Simulated: true,
            kpis,
            reports(ctx),
            tab == "overview" ? Alerts(metrics, period, scope) : [],
            ScopeOf(tab, kpis, scope));
    }

    /// <summary>KPI hiện được khi người xem có quyền xem màn gốc của nó, và không bị bỏ do chỉ xem phòng mình.</summary>
    private static bool IsKpiVisible(string code, AccessScope scope) =>
        HomeTab.TryGetValue(code, out var home)
        && scope.CanView(home)
        && !(scope.Workforce == WorkforceScope.Own && HiddenForOwnScope.Contains(code));

    /// <summary>Báo cho giao diện biết số nhân sự và lương trong response chỉ là của 1 phòng.</summary>
    private ScopeDto? ScopeOf(string tab, IReadOnlyList<KpiValueDto> kpis, AccessScope scope)
    {
        if (scope.Workforce != WorkforceScope.Own || scope.DepartmentCode is not { } code) return null;
        var hasWorkforceNumbers = tab == "workforce" || kpis.Any(k => HomeTab.GetValueOrDefault(k.Code) == "workforce");
        if (!hasWorkforceNumbers) return null;
        var name = data.Departments.FirstOrDefault(d => d.Code == code)?.Name ?? code;
        return new ScopeDto(code, name);
    }

    private static KpiValueDto Kpi(PortMetrics metrics, string code, Period period)
    {
        var def = KpiRegistry.Get(code);
        var value = metrics.Value(code, period.Range);
        var target = metrics.Target(code, period.Range);
        var previousRange = period.Range.ShiftYears(-1);
        var previous = previousRange.Start >= metrics.DataStart ? metrics.Value(code, previousRange) : null;

        // Xu hướng 12 tháng gần nhất, kết thúc ở tháng cuối của kỳ.
        var lastMonth = new DateOnly(period.Range.End.Year, period.Range.End.Month, 1);
        var months = Enumerable.Range(0, 12).Select(i => lastMonth.AddMonths(i - 11)).ToList();
        var sparkline = months
            .Select(m => m < metrics.DataStart ? null : metrics.Value(code, DateRange.OfMonth(m.Year, m.Month)))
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
    /// Trả về đủ mọi mục người xem được thấy, mục nghiêm trọng trước, rồi tới mục lệch nhiều
    /// (theo % so với mục tiêu hoặc ngưỡng). Frontend tự thu gọn danh sách, không cắt bớt ở đây.
    /// </summary>
    private static List<AlertDto> Alerts(PortMetrics metrics, Period period, AccessScope scope)
    {
        var alerts = new List<(AlertDto Alert, double Weight)>();

        foreach (var def in KpiRegistry.All)
        {
            if (!IsKpiVisible(def.Code, scope)) continue;
            var value = metrics.Value(def.Code, period.Range);
            var target = metrics.Target(def.Code, period.Range);
            var status = KpiRegistry.Status(def, value, target);
            if (status is not ("warning" or "critical")) continue;

            var gap = PortMetrics.Div(value!.Value - target!.Value, Math.Abs(target.Value)) * 100;
            var detail = $"{ValueFormat.Format(def, value.Value)} · {def.TargetLabel.ToLowerInvariant()} {ValueFormat.Format(def, target.Value)}{GapText(def, value.Value, target.Value, gap)}";
            alerts.Add((new AlertDto(status, def.Name, detail, HomeTab.GetValueOrDefault(def.Code, "overview"),
                KpiCode: def.Code,
                Value: Round(value), Reference: Round(target),
                ReferenceKind: def.TargetKind == TargetKind.Plan ? "plan" : "threshold",
                Unit: def.Unit, Format: def.Format, Decimals: def.Decimals), Math.Abs(gap ?? 0)));
        }

        // Cảnh báo khu bãi và cẩu lấy từ số liệu khai thác: chỉ người xem được màn Hiệu suất khai thác.
        if (!scope.CanView("operations")) return Ordered(alerts);

        foreach (var block in metrics.Yard(period.Range).GroupBy(y => ReportFactory.Label(y.Block)))
        {
            if (PortMetrics.Pct(block.Sum(y => y.UsedTeu), block.Sum(y => y.CapacityTeu)) is not { } occupancy || occupancy <= YardCriticalPct)
                continue;
            // Trọng số tính bằng % vượt ngưỡng, cùng thang với % lệch mục tiêu của KPI.
            // Nếu lấy % chiếm dụng (~88) làm trọng số thì ô bãi luôn đè lên mọi KPI.
            alerts.Add((new AlertDto("critical", $"{block.Key} quá tải",
                $"Chiếm dụng {ValueFormat.Number(occupancy, 1)}% · ngưỡng {YardCriticalPct:0}%", "operations",
                ReportId: "op_yard",
                Value: Round(occupancy), Reference: YardCriticalPct, ReferenceKind: "threshold",
                Unit: "%", Format: KpiRegistry.Percent, Decimals: 1),
                (occupancy - YardCriticalPct) / YardCriticalPct * 100));
        }

        var gcrTarget = KpiRegistry.Get("gcr").FixedTarget!.Value;
        foreach (var crane in metrics.Shifts(period.Range).GroupBy(s => ReportFactory.Label(s.Crane)))
        {
            if (PortMetrics.Div(crane.Sum(s => s.Moves), crane.Sum(s => s.Hours)) is not { } gcr || gcr >= gcrTarget * 0.9)
                continue;
            alerts.Add((new AlertDto("warning", $"Cẩu {crane.Key} năng suất thấp",
                $"{ValueFormat.Number(gcr, 1)} moves/giờ · chỉ tiêu {gcrTarget:0}", "operations",
                ReportId: "op_cranes",
                Value: Round(gcr), Reference: gcrTarget, ReferenceKind: "threshold",
                Unit: "moves/giờ", Format: KpiRegistry.Number, Decimals: 1),
                (gcrTarget - gcr) / gcrTarget * 100));
        }

        return Ordered(alerts);
    }

    private static List<AlertDto> Ordered(List<(AlertDto Alert, double Weight)> alerts) => alerts
        .OrderBy(a => a.Alert.Severity == "critical" ? 0 : 1)
        .ThenByDescending(a => a.Weight)
        .Select(a => a.Alert)
        .ToList();

    /// <summary>
    /// Chênh lệch ghi trong cảnh báo KPI. KPI dạng % ghi bằng điểm %: biên lợi nhuận 39,9% so với kế hoạch 42,2%
    /// là "−2,3 điểm %", không phải "−5,5%". KPI khác ghi % tương đối so với mục tiêu.
    /// </summary>
    private static string GapText(KpiDefinition def, double value, double target, double? relativeGap)
    {
        if (def.Format == KpiRegistry.Percent)
        {
            // Lấy hiệu của 2 số đã làm tròn như khi hiển thị, để "39,9% · kế hoạch 42,2%" luôn đi với "−2,3 điểm %".
            var points = Math.Round(value, 1, MidpointRounding.AwayFromZero) - Math.Round(target, 1, MidpointRounding.AwayFromZero);
            return $" ({(points >= 0 ? "+" : "−")}{ValueFormat.Number(Math.Abs(points), 1)} điểm %)";
        }
        return relativeGap is null ? "" : $" ({ValueFormat.SignedPercent(relativeGap.Value)})";
    }

    private static PeriodDto ToDto(Period p) =>
        new(p.Type.ToString().ToLowerInvariant(), p.Year, p.Index, p.Label, Iso(p.Range.Start), Iso(p.Range.End), p.Partial);

    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd");

    private static double? Round(double? v) => v is null ? null : Math.Round(v.Value, 4);
}
