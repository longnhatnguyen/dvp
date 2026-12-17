using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using DvpDashboard.Api.Data;
using DvpDashboard.Api.Data.Tos;
using DvpDashboard.Api.Kpi;

namespace DvpDashboard.Api.Features;

public sealed class DashboardService(SyncedFactSource facts, DepartmentCatalog departments, TimeProvider time)
{
    /// <summary>
    /// KPI của từng màn (contract v1.6 mục 8). Báo cáo và nhóm số liệu cần nạp khai ở handler của màn (Features/&lt;Màn&gt;/Get&lt;Màn&gt;Query.cs).
    /// Thêm màn thì thêm cả ở đây lẫn <see cref="DashboardQuery.For"/>.
    /// </summary>
    private static readonly Dictionary<string, string[]> Tabs = new()
    {
        ["overview"] = ["teu", "vessel_calls", "bph", "port_stay", "revenue", "teu_per_worker"],
        ["throughput"] = ["teu", "vessel_calls", "boxes", "teu_per_call", "empty_ratio"],
        ["operations"] = ["bph", "port_stay", "berth_occupancy", "dwell_time", "truck_turnaround"],
        ["workforce"] = ["headcount", "teu_per_worker"],
        ["finance"] = ["revenue", "revenue_per_teu"],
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
    /// Ngày đầu của kỳ báo cáo (contract v1.6 mục 8): tháng đầu có thể có số đủ, tính từ ngày đồng bộ sớm nhất
    /// (không muộn hơn <see cref="TosRules.FirstSyncFrom"/>, để chưa đồng bộ vẫn chọn được kỳ và thấy số trống).
    /// </summary>
    public DateOnly DataStart => TosRules.FirstReportableMonth(
        facts.SyncedStart is { } start && start < TosRules.FirstSyncFrom ? start : TosRules.FirstSyncFrom);

    /// <summary>Ngày cuối của kỳ báo cáo: ngày cuối đã đồng bộ; chưa đồng bộ lần nào thì hôm nay (giờ Việt Nam).</summary>
    public DateOnly ReportingEnd => facts.SyncedEnd ?? TosRules.TodayInVietnam(time);

    public bool HasYear(int year) => year >= DataStart.Year && year <= ReportingEnd.Year;

    public async Task<MetaDto> GetMetaAsync(CancellationToken ct)
    {
        var (start, end) = (DataStart, ReportingEnd);
        var period = Period.Resolve(PeriodType.Month, end.Year, end.Month, start, end)!;
        return new MetaDto(Iso(start), Iso(end), ToDto(period), Simulated: false, IsoTime.Utc(await facts.LastSyncAtAsync(ct)));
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
        return Period.Resolve(periodType.Value, year ?? end.Year, index ?? defaultIndex, DataStart, end);
    }

    /// <summary>
    /// Dựng 1 màn cho 1 người xem. Mọi lọc theo quyền (contract mục 8) nằm ở đây, trong <see cref="TabReports"/> và khi nạp
    /// chấm công (<see cref="PortSnapshot.LoadAsync"/>), trước khi tính: KPI, báo cáo, cảnh báo người xem không được thấy thì không tính.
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
        return DashboardResult.Ok(await BuildAsync(query.Tab, period, query.Scope, needs, reports, ct));
    }

    private async Task<DashboardDto> BuildAsync(string tab, Period period, AccessScope scope,
        PortFactKinds needs, Func<ReportContext, IReadOnlyList<ReportDto>> reports, CancellationToken ct)
    {
        var snapshot = await PortSnapshot.LoadAsync(facts, PortSnapshot.WindowFor(period), DataStart, ReportingEnd, needs, scope, ct);
        var metrics = new PortMetrics(snapshot, scope);
        var ctx = new ReportContext(metrics, period, scope);
        var kpis = Tabs[tab].Where(c => IsKpiVisible(c, scope)).Select(c => Kpi(metrics, c, period)).ToList();
        var built = reports(ctx).Select(r => r with { Source = PortMetrics.SourceTos }).ToList();
        return new DashboardDto(
            tab,
            ToDto(period),
            "yoy",
            $"Cùng kỳ {period.Year - 1}",
            Iso(snapshot.ReportingEnd),
            Simulated: false,
            kpis,
            built,
            tab == "overview" ? Alerts(metrics, period, scope) : [],
            ScopeOf(tab, scope),
            IsoTime.Utc(snapshot.Coverage.LastSyncAtUtc));
    }

    /// <summary>
    /// KPI hiện được khi người xem có quyền xem màn gốc của nó. KPI nhân sự chỉ cho người xem mọi phòng: chấm công TOS không có phòng ban,
    /// nên phạm vi "own" không có số nào để lọc (contract v1.6 mục 8).
    /// </summary>
    private static bool IsKpiVisible(string code, AccessScope scope) =>
        HomeTab.TryGetValue(code, out var home)
        && scope.CanView(home)
        && !(home == "workforce" && scope.Workforce != WorkforceScope.All);

    /// <summary>Báo cho giao diện biết màn Nhân sự bị giới hạn vào 1 phòng (và vì thế trống, contract v1.6 mục 8).</summary>
    private ScopeDto? ScopeOf(string tab, AccessScope scope) =>
        tab == "workforce" && scope.Workforce == WorkforceScope.Own && scope.DepartmentCode is { } code
            ? new ScopeDto(code, departments.NameOf(code))
            : null;

    private static KpiValueDto Kpi(PortMetrics metrics, string code, Period period)
    {
        var def = KpiRegistry.Get(code);
        var value = metrics.Value(code, period.Range);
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
            Round(value), def.Threshold, KpiDefinition.TargetLabel, Round(previous),
            KpiRegistry.Status(def, value),
            sparkline.Select(Round).ToList(),
            months.Select(m => $"T{m.Month}/{m:yy}").ToList(),
            def.Formula,
            HomeTab.GetValueOrDefault(code, "overview"),
            PortMetrics.SourceTos,
            def.Threshold is null ? null : "fixed");
    }

    /// <summary>
    /// Danh sách "Cần chú ý": KPI vượt ngưỡng cố định (contract v1.6 mục 8). Không còn cảnh báo so kế hoạch, khu bãi, cẩu.
    /// Mục nghiêm trọng trước, rồi tới mục lệch nhiều (theo % so với ngưỡng). Frontend tự thu gọn danh sách, không cắt bớt ở đây.
    /// </summary>
    private static List<AlertDto> Alerts(PortMetrics metrics, Period period, AccessScope scope)
    {
        var alerts = new List<(AlertDto Alert, double Weight)>();
        foreach (var def in KpiRegistry.All)
        {
            if (def.Threshold is not { } threshold || !IsKpiVisible(def.Code, scope)) continue;
            var value = metrics.Value(def.Code, period.Range);
            var status = KpiRegistry.Status(def, value);
            if (status is not ("warning" or "critical")) continue;

            var gap = PortMetrics.Div(value!.Value - threshold, Math.Abs(threshold)) * 100;
            var detail = $"{ValueFormat.Format(def, value.Value)} · {KpiDefinition.TargetLabel.ToLowerInvariant()} {ValueFormat.Format(def, threshold)}{GapText(def, value.Value, threshold, gap)}";
            alerts.Add((new AlertDto(status, def.Name, detail, HomeTab.GetValueOrDefault(def.Code, "overview"),
                KpiCode: def.Code,
                Value: Round(value), Reference: threshold, ReferenceKind: "threshold",
                Unit: def.Unit, Format: def.Format, Decimals: def.Decimals, Source: PortMetrics.SourceTos), Math.Abs(gap ?? 0)));
        }
        return alerts
            .OrderBy(a => a.Alert.Severity == "critical" ? 0 : 1)
            .ThenByDescending(a => a.Weight)
            .Select(a => a.Alert)
            .ToList();
    }

    /// <summary>
    /// Chênh lệch ghi trong cảnh báo. KPI dạng % ghi bằng điểm %: tỷ lệ rỗng 31,2% so với ngưỡng 25% là "+6,2 điểm %",
    /// không phải "+24,8%". KPI khác ghi % tương đối so với ngưỡng.
    /// </summary>
    private static string GapText(KpiDefinition def, double value, double target, double? relativeGap)
    {
        if (def.Format == KpiRegistry.Percent)
        {
            // Lấy hiệu của 2 số đã làm tròn như khi hiển thị, để "31,2% · ngưỡng 25,0%" luôn đi với "+6,2 điểm %".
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
