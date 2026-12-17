using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using DvpDashboard.Api.Data.Tos;
using DvpDashboard.Api.Kpi;
using static DvpDashboard.Api.Features.ReportFactory;

namespace DvpDashboard.Api.Features;

/// <summary>
/// Danh sách báo cáo của từng tab. Thêm/bớt báo cáo chỉ sửa ở đây.
/// Báo cáo người xem không được thấy thì không dựng, chứ không dựng xong rồi bỏ.
/// <c>kpiCode</c> đặt cho báo cáo chi tiết đúng một KPI, để giao diện nhảy từ ô KPI hoặc cảnh báo tới đúng thẻ.
/// </summary>
public static class TabReports
{
    public static IReadOnlyList<ReportDto> Overview(ReportContext ctx)
    {
        var reports = new List<ReportDto>();
        if (ctx.Scope.CanView("throughput"))
            reports.Add(MonthlyCompare(ctx, "ov_teu", "Sản lượng thông qua theo tháng", "teu"));
        if (ctx.Scope.CanView("finance"))
            reports.Add(MonthlyCompare(ctx, "ov_profit", "Lợi nhuận trước thuế theo tháng", "profit"));
        return reports;
    }

    public static IReadOnlyList<ReportDto> Throughput(ReportContext ctx)
    {
        var metrics = ctx.Metrics;
        var uncovered = metrics.SyncCovers(ctx.Range) ? null : NotSyncedNote;
        var moves = metrics.Containers(ctx.Range).ToList();
        var lines = moves.GroupBy(c => Label(c.Operator)).ToList();
        var byLine = lines.Select(g => (g.Key, (double)g.Sum(c => c.Teu))).ToList();
        var lineCalls = lines.ToDictionary(g => g.Key, g => (double?)g.Select(c => c.ShipKey).Where(k => k.Length > 0).Distinct().Count());
        double Teu(Func<ContainerFact, bool> where) => moves.Where(where).Sum(c => c.Teu);

        var mix = new ReportDto(
            "tp_mix", "Cơ cấu sản lượng", ctx.Period.Label, "segments", "TEU", KpiRegistry.Number, 0, [], [],
            Groups:
            [
                new SegmentGroupDto("Tác nghiệp", "TEU",
                [
                    new("Dỡ", Teu(c => c.JobType == TosRules.Discharge)), new("Xếp", Teu(c => c.JobType == TosRules.Load)),
                ]),
                new SegmentGroupDto("Tình trạng", "TEU", [new("Có hàng", Teu(c => !c.IsEmpty)), new("Rỗng", Teu(c => c.IsEmpty))]),
                new SegmentGroupDto("Kích cỡ", "cont",
                    ContainerSizes.Union(moves.Select(c => c.Size))
                        .Select(size => new SegmentPartDto(TosRules.SizeLabel(size), moves.Where(c => c.Size == size).Sum(c => c.Boxes)))
                        .Where(p => p.Value > 0 || p.Name is "20'" or "40'")
                        .ToList()),
            ],
            Note: uncovered);

        var calendar = new ReportDto(
            "tp_calendar", "Sản lượng theo ngày", $"{ctx.Period.Label} · TEU/ngày", "calendar", "TEU", KpiRegistry.Number, 0, [], [],
            Calendar: metrics.ContainersByWorkDate(ctx.Range).GroupBy(c => c.WorkDate).OrderBy(g => g.Key)
                .Select(g => new CalendarPointDto(g.Key.ToString("yyyy-MM-dd"), g.Sum(c => c.Teu))).ToList(),
            Note: uncovered ?? "Theo ngày tác nghiệp ở cầu tàu. Số theo tháng ở các thẻ khác gom theo kỳ ghi nhận của chuyến, "
                + "nên chuyến giáp tháng có thể làm tổng lịch lệch tổng tháng.");

        return
        [
            MonthlyCompare(ctx, "tp_monthly", "Sản lượng thông qua theo tháng", "teu"),
            mix,
            Ranked("tp_lines", "Sản lượng theo hãng khai thác", $"{ctx.Period.Label} · TEU", "TEU", KpiRegistry.Number, 0, byLine,
                tableColumns: [("Lượt tàu", "lượt", KpiRegistry.Number, 0, n => lineCalls.GetValueOrDefault(n))], withShare: true)
                with { Note = uncovered },
            calendar,
            MonthlyCompare(ctx, "tp_calls", "Lượt tàu theo tháng", "vessel_calls"),
            RoroMonthly(ctx, "tp_roro_units", "Xe RoRo theo tháng", "xe", 0, x => x.Units),
            RoroMonthly(ctx, "tp_roro_tonnes", "Khối lượng RoRo theo tháng", "tấn", 1, x => x.Tonnes),
        ];
    }

    /// <summary>Cỡ container luôn có trên báo cáo cơ cấu, kể cả khi bằng 0.</summary>
    private static readonly string[] ContainerSizes = ["2", "4", "L"];

    /// <summary>Mã CargoClass RoRo luôn có trên báo cáo, kể cả khi bằng 0 (contract mục 12.2).</summary>
    private static readonly string[] RoroClasses = ["1", "3"];

    private const string NotSyncedNote = "Chưa đồng bộ số TOS cho kỳ này.";

    /// <summary>RoRo theo tháng (kỳ ghi nhận), chồng theo CargoClass. Tháng chưa đồng bộ là trống, không phải 0.</summary>
    private static ReportDto RoroMonthly(ReportContext ctx, string id, string title, string unit, int decimals, Func<RoroFact, double> value)
    {
        var year = new DateRange(ctx.YearMonths[0].Start, ctx.YearMonths[^1].End);
        var classes = RoroClasses.Union(ctx.Metrics.Roro(year).Select(x => x.CargoClass)).ToList();
        return MonthlyStacked(ctx, id, title, unit, KpiRegistry.Number, decimals,
            classes.Select(cls => (TosRules.RoroClassLabel(cls),
                (Func<DateRange, double?>)(m => ctx.Metrics.SyncCovers(m)
                    ? ctx.Metrics.Roro(m).Where(x => x.CargoClass == cls).Sum(value)
                    : null)))
                .ToList(),
            synced: true);
    }

    /// <summary>Báo cáo có chuỗi thực hiện lấy từ số TOS khi màn đã nạp số TOS (contract mục 8, nguồn số).</summary>
    private static readonly HashSet<string> SyncedReports =
        ["ov_teu", "tp_monthly", "tp_mix", "tp_lines", "tp_calendar", "tp_calls", "tp_roro_units", "tp_roro_tonnes"];

    public static string SourceOf(ReportDto report, PortMetrics metrics) =>
        metrics.HasSyncedThroughput && SyncedReports.Contains(report.Id) ? PortMetrics.SourceTos : PortMetrics.SourceMock;

    public static IReadOnlyList<ReportDto> Operations(ReportContext ctx)
    {
        var shifts = ctx.Metrics.Shifts(ctx.Range).GroupBy(s => Label(s.Crane)).OrderBy(g => g.Key).ToList();
        var craneMoves = shifts.ToDictionary(g => g.Key, g => (double?)g.Sum(s => s.Moves));
        var craneHours = shifts.ToDictionary(g => g.Key, g => (double?)g.Sum(s => s.Hours));
        var gcrTarget = KpiRegistry.Get("gcr").FixedTarget!.Value;

        var yard = Finite(ctx.Metrics.Yard(ctx.Range).GroupBy(y => Label(y.Block)).OrderBy(g => g.Key)
            .Select(g => (g.Key, PortMetrics.Pct(g.Sum(y => y.UsedTeu), g.Sum(y => y.CapacityTeu)))));
        var equipmentGroups = ctx.Metrics.Equipment(ctx.Range).GroupBy(e => Label(e.Type)).ToList();
        var equipment = equipmentGroups.Select(g => (g.Key, g.Average(e => e.AvailabilityPct))).ToList();
        var units = equipmentGroups.ToDictionary(g => g.Key, g => (double?)g.Max(e => e.Units));

        double? AvgCall(DateRange m, Func<Data.VesselCall, double> f)
        {
            var list = ctx.Metrics.Calls(m).ToList();
            return list.Count == 0 ? null : list.Average(f);
        }

        return
        [
            Ranked("op_cranes", "Năng suất từng cẩu bờ", $"{ctx.Period.Label} · moves/giờ", "moves/giờ", KpiRegistry.Number, 1,
                Finite(shifts.Select(g => (g.Key, PortMetrics.Div(g.Sum(s => s.Moves), g.Sum(s => s.Hours))))),
                thresholds: [new ThresholdDto($"Chỉ tiêu {gcrTarget:0}", gcrTarget, "target")],
                tableColumns:
                [
                    ("Moves", "moves", KpiRegistry.Number, 0, n => craneMoves.GetValueOrDefault(n)),
                    ("Giờ làm việc", "giờ", KpiRegistry.Number, 0, n => craneHours.GetValueOrDefault(n)),
                ],
                kpiCode: "gcr"),
            MonthlyLines(ctx, "op_productivity", "Năng suất cẩu bờ và giải phóng tàu", "gcr", "bph"),
            MonthlyStacked(ctx, "op_vessel_time", "Thời gian bình quân 1 lượt tàu ở cảng", "giờ", KpiRegistry.Number, 1,
            [
                ("Làm hàng tại cầu", m => AvgCall(m, c => c.BerthHours)),
                ("Chờ cầu", m => AvgCall(m, c => c.WaitHours)),
                ("Thủ tục, hoa tiêu", m => AvgCall(m, c => c.OtherHours)),
            ],
            kpiCode: "port_stay"),
            Ranked("op_yard", "Chiếm dụng bãi theo khu", $"{ctx.Period.Label} · % sức chứa", "%", KpiRegistry.Percent, 1, yard,
                sortDescending: false,
                thresholds: [new ThresholdDto("Ngưỡng tối ưu 70%", 70, "warning"), new ThresholdDto("Quá tải 85%", 85, "critical")],
                kpiCode: "yard_occupancy"),
            MonthlyLines(ctx, "op_occupancy", "Chiếm dụng cầu bến và bãi", "berth_occupancy", "yard_occupancy"),
            Ranked("op_equipment", "Mức sẵn sàng thiết bị", $"{ctx.Period.Label} · %", "%", KpiRegistry.Percent, 1, equipment,
                thresholds: [new ThresholdDto("Chỉ tiêu 93%", 93, "target")],
                tableColumns: [("Số thiết bị", "chiếc", KpiRegistry.Number, 0, n => units.GetValueOrDefault(n))],
                kpiCode: "equipment_availability"),
        ];
    }

    public static IReadOnlyList<ReportDto> Workforce(ReportContext ctx)
    {
        double Sum(DateRange m, Func<Data.WorkforceMonth, double> f) => ctx.Metrics.Workforce(m).Sum(f);

        var structure = MonthlyStacked(ctx, "wf_structure", "Cơ cấu quỹ lương theo tháng", "VND", KpiRegistry.Currency, 1,
        [
            ("Lương cơ bản", m => Sum(m, w => w.BasicPay)),
            ("Lương khoán sản lượng", m => Sum(m, w => w.OutputPay)),
            ("Phụ cấp", m => Sum(m, w => w.Allowance)),
            ("Tăng ca", m => Sum(m, w => w.OvertimePay)),
        ],
        kpiCode: "payroll");

        // Chỉ xem phòng mình: bỏ báo cáo so sánh giữa các phòng và báo cáo trộn lương phòng mình với sản lượng toàn cảng.
        if (ctx.Scope.Workforce == WorkforceScope.Own) return [structure];

        var depts = ctx.Metrics.Workforce(ctx.Range).GroupBy(w => Label(w.Department)).ToList();
        var monthsInRange = Math.Max(1, ctx.Range.MonthStarts().Count());
        var avgHeadcount = depts.ToDictionary(g => g.Key, g => g.Average(w => (double)w.Headcount));
        var payroll = depts.ToDictionary(g => g.Key, g => (double?)g.Sum(w => w.TotalPay));
        var income = depts.ToDictionary(g => g.Key, g => PortMetrics.Div(g.Sum(w => w.TotalPay), g.Sum(w => w.Headcount)));
        var otPerHead = depts.ToDictionary(g => g.Key, g => PortMetrics.Div(g.Sum(w => w.OvertimeHours), g.Sum(w => w.Headcount)));

        return
        [
            MonthlyCompare(ctx, "wf_productivity", "Năng suất lao động theo tháng", "teu_per_worker"),
            MonthlyCompare(ctx, "wf_payroll_per_teu", "Chi phí lương trên mỗi TEU", "payroll_per_teu",
                $"Theo tháng năm {ctx.Period.Year} · VND/TEU — thấp hơn là tốt"),
            structure,
            Ranked("wf_dept", "Lao động và quỹ lương theo phòng/đội", $"{ctx.Period.Label} · người (bình quân)", "người", KpiRegistry.Number, 0,
                avgHeadcount.Select(kv => (kv.Key, kv.Value)).ToList(),
                tableColumns:
                [
                    ("Quỹ lương", "VND", KpiRegistry.Currency, 1, n => payroll.GetValueOrDefault(n)),
                    ("Thu nhập BQ/tháng", "VND", KpiRegistry.Currency, 1, n => income.GetValueOrDefault(n)),
                ],
                kpiCode: "headcount"),
            Ranked("wf_overtime", "Giờ tăng ca bình quân theo phòng/đội", $"{ctx.Period.Label} · giờ/người/tháng", "giờ", KpiRegistry.Number, 1,
                Finite(otPerHead.Select(kv => (kv.Key, kv.Value))),
                kpiCode: "overtime_hours"),
        ];
    }

    public static IReadOnlyList<ReportDto> Finance(ReportContext ctx)
    {
        var finance = ctx.Metrics.Finance(ctx.Range).ToList();
        var revenue = Aggregate(finance.Select(f => f.Revenue));
        var cost = Aggregate(finance.Select(f => f.Cost));
        var totalRevenue = revenue.Sum(r => r.Value);
        var costItems = cost.OrderByDescending(c => c.Value).ToList();

        // Kỳ chưa có số tài chính (sau ngày cuối của mock, contract v1.5) thì báo cáo trống như các bảng xếp hạng, không phải 0 → 0.
        var waterfall = new ReportDto(
            "fn_waterfall", "Từ doanh thu đến lợi nhuận", $"{ctx.Period.Label} · VND", "waterfall", "VND", KpiRegistry.Currency, 1,
            finance.Count == 0 ? [] : ["Doanh thu", .. costItems.Select(c => c.Name), "Lợi nhuận"],
            [new SeriesDto("Giá trị", "actual", finance.Count == 0 ? []
                : [totalRevenue, .. costItems.Select(c => (double?)-c.Value), totalRevenue - cost.Sum(c => c.Value)])]);

        return
        [
            MonthlyCompare(ctx, "fn_revenue", "Doanh thu theo tháng", "revenue"),
            MonthlyCompare(ctx, "fn_profit", "Lợi nhuận trước thuế theo tháng", "profit"),
            waterfall,
            Ranked("fn_revenue_mix", "Cơ cấu doanh thu theo dịch vụ", $"{ctx.Period.Label} · VND", "VND", KpiRegistry.Currency, 1,
                revenue, withShare: true),
            Ranked("fn_cost_mix", "Cơ cấu chi phí", $"{ctx.Period.Label} · VND", "VND", KpiRegistry.Currency, 1, cost, withShare: true,
                kpiCode: "cost"),
            MonthlyLines(ctx, "fn_unit", "Doanh thu và chi phí trên mỗi TEU", "revenue_per_teu", "cost_per_teu"),
        ];
    }

    /// <summary>Bỏ mục không tính được (mẫu số bằng 0) khỏi bảng xếp hạng thay vì làm hỏng cả báo cáo.</summary>
    private static List<(string Name, double Value)> Finite(IEnumerable<(string Name, double? Value)> items) =>
        items.Where(i => i.Value is not null).Select(i => (i.Name, i.Value!.Value)).ToList();

    private static List<(string Name, double Value)> Aggregate(IEnumerable<IReadOnlyDictionary<string, double>> rows) =>
        rows.SelectMany(r => r).GroupBy(kv => kv.Key).Select(g => (g.Key, g.Sum(kv => kv.Value))).ToList();
}
