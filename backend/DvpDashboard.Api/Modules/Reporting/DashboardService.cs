using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Reporting.Kpi;
using DvpDashboard.Api.Modules.Reporting.Public;
using DvpDashboard.Api.Modules.Shared;

namespace DvpDashboard.Api.Modules.Reporting;

public sealed class DashboardService(SyncedFactSource facts, DepartmentCatalog departments, TimeProvider time)
{
    /// <summary>
    /// KPI của từng màn (contract v1.7 mục 8). Tổng quan chỉ có Container và RoRo. Báo cáo và nhóm số liệu cần nạp khai ở handler của màn (Features/&lt;Màn&gt;/Get&lt;Màn&gt;Query.cs).
    /// Thêm màn thì thêm cả ở đây lẫn <see cref="DashboardQuery.For"/>.
    /// </summary>
    private static readonly Dictionary<string, string[]> Tabs = new()
    {
        ["overview"] = ["teu", "vessel_calls", "bph", "port_stay", "roro_units", "roro_tonnes"],
        ["throughput"] = ["teu", "vessel_calls", "boxes", "teu_per_call", "empty_ratio"],
        ["roro"] = ["roro_units", "roro_tonnes", "roro_calls", "roro_units_per_call"],
        ["operations"] = ["bph", "port_stay", "berth_occupancy", "dwell_time", "truck_turnaround"],
        ["workforce"] = ["headcount", "teu_per_worker"],
        ["finance"] = ["revenue", "revenue_per_teu"],
        // v1.19 mục 20.3: chế độ Định kỳ của 2 module Điều hành (SelfContainedTabs).
        ["opc_period"] = ["teu", "teu_plan", "teu_plan_pct", "bph", "truck_turnaround"],
        ["opr_period"] = ["roro_units", "roro_plan", "roro_plan_pct", "roro_uph", "roro_yard_avg"],
    };

    /// <summary>
    /// (v1.19) Màn có nút "Chỉ tiêu" riêng cho mọi KPI của nó (<c>opc.pd_summary</c>, <c>opr.pd_summary</c>), kể cả KPI trùng mã với màn cũ
    /// (<c>teu</c>, <c>bph</c>…): KPI ở đây hiện theo nút summary của chính màn, ô KPI trỏ về chính màn. Không phải "màn gốc" của KPI nào.
    /// </summary>
    private static readonly HashSet<string> SelfContainedTabs = ["opc_period", "opr_period"];

    /// <summary>
    /// Tab chi tiết chứa KPI — dùng làm đích khi bấm vào ô KPI/cảnh báo ở Tổng quan, và là "màn gốc" mà nút "Chỉ tiêu và cảnh báo"
    /// (<c>*_summary</c>) quyết định ai được thấy KPI đó (contract v1.9 mục 8).
    /// </summary>
    private static readonly Dictionary<string, string> HomeTab = Tabs
        .Where(t => t.Key != "overview" && !SelfContainedTabs.Contains(t.Key))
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

    /// <summary>Kiểu kỳ và chế độ so sánh bộ chọn kỳ được gửi (contract v1.8 mục 15.5), đúng thứ tự hiển thị.</summary>
    private static readonly string[] PeriodTypes = ["day", "week", "month", "quarter", "year", "mtd", "qtd", "ytd", "custom"];
    private static readonly string[] CompareModes = ["prev", "yoy"];

    public async Task<MetaDto> GetMetaAsync(CancellationToken ct)
    {
        var (start, end) = (DataStart, ReportingEnd);
        var period = Period.Resolve(PeriodType.Month, end.Year, end.Month, start, end)!;
        return new MetaDto(Iso(start), Iso(end), ToDto(period), Simulated: false, IsoTime.Utc(await facts.LastSyncAtAsync(ct)),
            PeriodTypes, CompareModes, Period.MaxCustomDays);
    }

    /// <summary>
    /// Dựng kỳ từ tham số đã đúng kiểu (contract v1.7 mục 15.1), hoặc lỗi của đúng 1 trường. Tham số không dùng cho kiểu kỳ thì bỏ qua.
    /// </summary>
    public PeriodResolution ResolvePeriod(string? type, int? year, int? index, DateOnly? date, DateOnly? from, DateOnly? to)
    {
        var (start, end) = (DataStart, ReportingEnd);
        var outside = $"nằm ngoài phạm vi dữ liệu ({new DateRange(start, end).Text}).";
        switch (type)
        {
            case null or "month" or "quarter" or "year" or "week":
            {
                var periodType = type switch
                {
                    "quarter" => PeriodType.Quarter,
                    "year" => PeriodType.Year,
                    "week" => PeriodType.Week,
                    _ => PeriodType.Month,
                };
                var y = year ?? (periodType == PeriodType.Week ? Period.IsoYear(end) : end.Year);
                var defaultIndex = periodType switch
                {
                    PeriodType.Month => end.Month,
                    PeriodType.Quarter => (end.Month - 1) / 3 + 1,
                    PeriodType.Week => Period.IsoWeek(end),
                    _ => 1,
                };
                if (Period.Resolve(periodType, y, index ?? defaultIndex, start, end) is { } period) return Ok(period);
                var yearInRange = periodType == PeriodType.Week
                    ? y >= Period.IsoYear(start) && y <= Period.IsoYear(end)
                    : HasYear(y);
                return PeriodResolution.Invalid(year is not null && !yearInRange ? "year" : "index",
                    "Kỳ báo cáo không hợp lệ hoặc nằm ngoài phạm vi dữ liệu.");
            }
            case "day" or "mtd" or "qtd" or "ytd":
            {
                var d = date ?? end;
                if (d < start || d > end) return PeriodResolution.Invalid("date", $"Ngày {outside}");
                var dateType = type switch
                {
                    "day" => PeriodType.Day,
                    "mtd" => PeriodType.Mtd,
                    "qtd" => PeriodType.Qtd,
                    _ => PeriodType.Ytd,
                };
                return Ok(Period.OfDate(dateType, d, start));
            }
            case "custom":
            {
                if (from is not { } f) return PeriodResolution.Invalid("from", "Chọn ngày bắt đầu.");
                if (to is not { } t) return PeriodResolution.Invalid("to", "Chọn ngày kết thúc.");
                if (f > t) return PeriodResolution.Invalid("to", "Ngày kết thúc phải từ ngày bắt đầu trở đi.");
                if (new DateRange(f, t).Days > Period.MaxCustomDays)
                    return PeriodResolution.Invalid("to", $"Khoảng tuỳ chọn dài tối đa {Period.MaxCustomDays} ngày.");
                if (f < start) return PeriodResolution.Invalid("from", $"Ngày bắt đầu {outside}");
                if (t > end) return PeriodResolution.Invalid("to", $"Ngày kết thúc {outside}");
                return Ok(Period.Custom(f, t));
            }
            default:
                return PeriodResolution.Invalid("periodType", "Kiểu kỳ báo cáo không hợp lệ.");
        }

        static PeriodResolution Ok(Period period) => new(period, null);
    }

    /// <summary>
    /// Dựng 1 màn cho 1 người xem. Mọi lọc theo quyền (contract mục 8) nằm ở đây, trong <see cref="TabReports"/> và khi nạp
    /// chấm công (<see cref="PortSnapshot.LoadAsync"/>), trước khi tính: KPI, báo cáo, cảnh báo người xem không được thấy thì không tính.
    /// </summary>
    /// <remarks>
    /// <paramref name="needs"/>: nhóm số liệu màn cần; thiếu nhóm nào mà KPI/báo cáo lại đọc thì <see cref="PortSnapshot"/> ném lỗi.
    /// </remarks>
    public async ValueTask<DashboardResult> HandleAsync(
        DashboardQuery query, PortFactKinds needs, Func<ReportContext, IReadOnlyList<ReportSpec>> reports, CancellationToken ct)
    {
        // Tham số kỳ chỉ được kiểm ở PeriodValidationBehavior (1 chỗ duy nhất trả lỗi 400). Ở đây chỉ dựng lại kỳ (thuần, rẻ);
        // tới được đây với tham số sai nghĩa là handler bị gọi không qua pipeline: lỗi lập trình, không phải lỗi người dùng.
        var resolved = query.Period.Resolve(this);
        var period = resolved.Period ?? throw new InvalidOperationException(
            $"{query.GetType().Name} tới handler với tham số kỳ sai ({resolved.Error?.Field}): phải gửi qua ISender để PeriodValidationBehavior kiểm.");
        return DashboardResult.Ok(await BuildAsync(query.Tab, period, Comparison.For(period, resolved.Compare), query.Scope, needs, reports, ct));
    }

    private async Task<DashboardDto> BuildAsync(string tab, Period period, Comparison comparison, AccessScope scope,
        PortFactKinds needs, Func<ReportContext, IReadOnlyList<ReportSpec>> reports, CancellationToken ct)
    {
        var axis = ReportAxis.For(period, comparison, ReportingEnd);
        // Nạp đúng các khoảng màn sẽ đọc: kỳ, kỳ so sánh, xu hướng 12 tháng của ô KPI, mọi ô biểu đồ và ô so sánh của chúng.
        var window = PortSnapshot.WindowCovering(
            new[] { period.Range, comparison.Range, new DateRange(SparklineMonths(period)[0], period.Range.End) }
                .Concat(axis.Cells.SelectMany(c => new[] { c.Range, c.Compare })));
        var snapshot = await PortSnapshot.LoadAsync(facts, window, DataStart, ReportingEnd, needs, scope, ct);
        var metrics = new PortMetrics(snapshot, scope);
        var ctx = new ReportContext(metrics, period, comparison, axis, scope);
        var kpis = SelfContainedTabs.Contains(tab)
            ? scope.CanViewSummary(tab) ? Tabs[tab].Select(c => Kpi(metrics, c, period, comparison) with { Tab = tab }).ToList() : []
            : Tabs[tab].Where(c => IsKpiVisible(c, scope)).Select(c => Kpi(metrics, c, period, comparison)).ToList();
        // Lọc trên id trước khi dựng: báo cáo ngoài quyền không được tính, không có trong response (contract v1.9 mục 8).
        var built = reports(ctx)
            .Where(spec => scope.CanViewReport(spec.Id))
            .Select(spec => spec.Build(spec.Id) with { Source = PortMetrics.SourceTos, Actions = scope.ReportActions(spec.Id) })
            .ToList();
        return new DashboardDto(
            tab,
            ToDto(period),
            comparison.Code,
            comparison.Label,
            Iso(snapshot.ReportingEnd),
            Simulated: false,
            kpis,
            built,
            tab == "overview" ? Alerts(metrics, period, scope) : [],
            ScopeOf(tab, scope),
            IsoTime.Utc(snapshot.Coverage.LastSyncAtUtc),
            Iso(comparison.Range.Start),
            Iso(comparison.Range.End),
            axis.Granularity);
    }

    /// <summary>Xu hướng 12 tháng của ô KPI, kết thúc ở tháng của ngày cuối kỳ (mọi kiểu kỳ, theo kỳ ghi nhận).</summary>
    private static IReadOnlyList<DateOnly> SparklineMonths(Period period)
    {
        var lastMonth = TosRules.MonthOf(period.Range.End);
        return Enumerable.Range(0, 12).Select(i => lastMonth.AddMonths(i - 11)).ToList();
    }

    /// <summary>
    /// KPI hiện được (ở màn gốc lẫn Tổng quan, kèm cảnh báo của nó) khi người xem có nút summary của màn gốc (contract v1.9 mục 8).
    /// KPI nhân sự chỉ cho người xem mọi phòng: chấm công TOS không có phòng ban, nên phạm vi "own" không có số nào để lọc (v1.6).
    /// </summary>
    private static bool IsKpiVisible(string code, AccessScope scope) =>
        HomeTab.TryGetValue(code, out var home)
        && scope.CanViewSummary(home)
        && !(home == "workforce" && scope.Workforce != WorkforceScope.All);

    /// <summary>Báo cho giao diện biết màn Nhân sự bị giới hạn vào 1 phòng (và vì thế trống, contract v1.6 mục 8).</summary>
    private ScopeDto? ScopeOf(string tab, AccessScope scope) =>
        tab == "workforce" && scope.Workforce == WorkforceScope.Own && scope.DepartmentCode is { } code
            ? new ScopeDto(code, departments.NameOf(code))
            : null;

    private static KpiValueDto Kpi(PortMetrics metrics, string code, Period period, Comparison comparison)
    {
        var def = KpiRegistry.Get(code);
        var value = metrics.Value(code, period.Slice);
        // Kỳ so sánh gom cùng cách với kỳ đang xem (contract v1.7 mục 15.3), không thì so 2 thứ khác nhau.
        var previous = comparison.Range.Start >= metrics.DataStart ? metrics.Value(code, new Slice(comparison.Range, period.Basis)) : null;

        var months = SparklineMonths(period);
        var sparkline = months
            .Select(m => m < metrics.DataStart ? null : metrics.Value(code, new Slice(DateRange.OfMonth(m.Year, m.Month), Basis.Recording)))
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
            var value = metrics.Value(def.Code, period.Slice);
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
        new(p.Type.ToString().ToLowerInvariant(), p.Year, p.Index, p.Label, Iso(p.Range.Start), Iso(p.Range.End), p.Partial,
            p.Basis == Basis.WorkDate ? "workDate" : "recording");

    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd");

    private static double? Round(double? v) => v is null ? null : Math.Round(v.Value, 4);
}
