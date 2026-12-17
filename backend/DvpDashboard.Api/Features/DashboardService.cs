using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using DvpDashboard.Api.Data;
using DvpDashboard.Api.Data.Tos;
using DvpDashboard.Api.Kpi;

namespace DvpDashboard.Api.Features;

public sealed class DashboardService(IPortDataSource data, ThroughputSource throughput)
{
    /// <summary>Ngưỡng quá tải của khu bãi (% sức chứa), cùng giá trị với đường ngưỡng trên biểu đồ op_yard.</summary>
    private const double YardCriticalPct = 85;

    /// <summary>KPI trộn lương của 1 phòng với sản lượng toàn cảng: vô nghĩa và bị bỏ khi chỉ xem phòng mình.</summary>
    private static readonly HashSet<string> HiddenForOwnScope = ["payroll_per_teu", "teu_per_worker"];

    /// <summary>
    /// KPI của từng màn. Báo cáo và nhóm số liệu cần nạp khai ở handler của màn (Features/&lt;Màn&gt;/Get&lt;Màn&gt;Query.cs).
    /// Thêm màn thì thêm cả ở đây lẫn <see cref="DashboardQuery.For"/>.
    /// </summary>
    private static readonly Dictionary<string, string[]> Tabs = new()
    {
        ["overview"] = ["teu", "vessel_calls", "gcr", "port_stay", "revenue", "profit", "payroll", "teu_per_worker"],
        ["throughput"] = ["teu", "vessel_calls", "boxes", "teu_per_call", "empty_ratio"],
        ["operations"] = ["gcr", "bph", "port_stay", "berth_occupancy", "yard_occupancy", "dwell_time", "truck_turnaround", "equipment_availability"],
        ["workforce"] = ["headcount", "payroll", "avg_income", "payroll_per_teu", "teu_per_worker", "overtime_hours"],
        ["finance"] = ["revenue", "cost", "profit", "margin", "revenue_per_teu", "cost_per_teu"],
    };

    /// <summary>
    /// Tab chi tiết chứa KPI — dùng làm đích khi bấm vào ô KPI/cảnh báo ở Tổng quan,
    /// và là "màn gốc" quyết định ai được thấy KPI đó.
    /// </summary>
    private static readonly Dictionary<string, string> HomeTab = Tabs
        .Where(t => t.Key != "overview")
        .SelectMany(t => t.Value.Select(k => (k, t.Key)))
        .GroupBy(x => x.k)
        .ToDictionary(g => g.Key, g => g.First().Key);

    /// <summary>
    /// Ngày cuối của kỳ báo cáo = max(ngày cuối của số mock, ngày cuối đã đồng bộ TOS) (contract v1.5, mục 8).
    /// Màn mock xem kỳ sau ngày cuối của mock thì có số rỗng, không bị từ chối.
    /// </summary>
    public DateOnly ReportingEnd => throughput.SyncedEnd is { } synced && synced > data.DataEnd ? synced : data.DataEnd;

    public bool HasYear(int year) => year >= data.DataStart.Year && year <= ReportingEnd.Year;

    public async Task<MetaDto> GetMetaAsync(CancellationToken ct)
    {
        var end = ReportingEnd;
        var period = Period.Resolve(PeriodType.Month, end.Year, end.Month, data.DataStart, end)!;
        // Simulated: các màn Khai thác, Tài chính, Nhân sự và kế hoạch còn là mock.
        return new MetaDto(Iso(data.DataStart), Iso(end), ToDto(period), Simulated: true,
            IsoTime.Utc(await throughput.LastSyncAtAsync(ct)));
    }

    public Period? ResolvePeriod(string? type, int? year, int? index)
    {
        var end = ReportingEnd;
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
    /// <remarks>
    /// <paramref name="needs"/>: nhóm số liệu màn cần; thiếu nhóm nào mà KPI/báo cáo lại đọc thì <see cref="PortSnapshot"/> ném lỗi.
    /// </remarks>
    public async ValueTask<DashboardResult> HandleAsync(
        DashboardQuery query, PortFactKinds needs, Func<ReportContext, IReadOnlyList<ReportDto>> reports, CancellationToken ct)
    {
        // Tham số kỳ chỉ được kiểm ở PeriodValidationBehavior (1 chỗ duy nhất trả lỗi 400). Ở đây chỉ dựng lại kỳ (thuần, rẻ);
        // tới được đây với tham số sai nghĩa là handler bị gọi không qua pipeline: lỗi lập trình, không phải lỗi người dùng.
        var resolved = query.Period.Resolve(this);
        var period = resolved.Period ?? throw new InvalidOperationException(
            $"{query.GetType().Name} tới handler với tham số kỳ sai ({resolved.Error?.Field}): phải gửi qua ISender để PeriodValidationBehavior kiểm.");
        return DashboardResult.Ok(await BuildAsync(query.Tab, period, resolved.Yoy, query.Scope, needs, reports, ct));
    }

    private async Task<DashboardDto> BuildAsync(string tab, Period period, bool yoy, AccessScope scope,
        PortFactKinds needs, Func<ReportContext, IReadOnlyList<ReportDto>> reports, CancellationToken ct)
    {
        var kpiCodes = Tabs[tab];
        var snapshot = await PortSnapshot.LoadAsync(data, throughput, PortSnapshot.WindowFor(period), ReportingEnd, needs, scope, ct);
        var metrics = new PortMetrics(snapshot, scope);
        var ctx = new ReportContext(metrics, period, yoy, scope);
        var kpis = kpiCodes.Where(c => IsKpiVisible(c, scope)).Select(c => Kpi(metrics, c, period)).ToList();
        var built = reports(ctx).Select(r => r with { Source = TabReports.SourceOf(r, metrics) }).ToList();
        return new DashboardDto(
            tab,
            ToDto(period),
            yoy ? "yoy" : "plan",
            yoy ? $"Cùng kỳ {period.Year - 1}" : "Kế hoạch",
            Iso(snapshot.ReportingEnd),
            Simulated: kpis.Any(k => k.Source == PortMetrics.SourceMock) || built.Any(r => r.Source == PortMetrics.SourceMock),
            kpis,
            built,
            tab == "overview" ? Alerts(metrics, period, scope) : [],
            ScopeOf(tab, kpis, scope),
            snapshot.HasThroughput ? IsoTime.Utc(snapshot.Throughput.LastSyncAtUtc) : null);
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
        var source = metrics.SourceOf(code);
        var targetSource = target is null ? null : def.TargetKind == TargetKind.Fixed ? "fixed" : "mock";
        // Số thật so với kế hoạch giả: "none" = không đánh giá (contract v1.5.1). Vẫn trả target để giao diện hiện kèm nhãn mock.
        // Khác KPI TOS có chỉ tiêu cố định (targetSource "fixed"): vẫn có status.
        var status = source == PortMetrics.SourceTos && targetSource == "mock" ? "none" : KpiRegistry.Status(def, value, target);

        return new KpiValueDto(
            code, def.Name, def.Unit, def.Format, def.Decimals, def.Direction.ToString(),
            Round(value), Round(target), def.TargetLabel, Round(previous),
            status,
            sparkline.Select(Round).ToList(),
            months.Select(m => $"T{m.Month}/{m:yy}").ToList(),
            def.Formula,
            HomeTab.GetValueOrDefault(code, "overview"),
            source,
            targetSource);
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
            // Số thật so với kế hoạch mock thì lệch là do mock, không phải do cảng: không cảnh báo (contract v1.5, mục 8).
            // Khác KPI TOS có chỉ tiêu cố định (empty_ratio): chỉ tiêu đó không phải mock, vẫn cảnh báo.
            var source = metrics.SourceOf(def.Code);
            if (source == PortMetrics.SourceTos && def.TargetKind == TargetKind.Plan) continue;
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
                Unit: def.Unit, Format: def.Format, Decimals: def.Decimals, Source: source), Math.Abs(gap ?? 0)));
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
                Unit: "%", Format: KpiRegistry.Percent, Decimals: 1, Source: PortMetrics.SourceMock),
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
                Unit: "moves/giờ", Format: KpiRegistry.Number, Decimals: 1, Source: PortMetrics.SourceMock),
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
