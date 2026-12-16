using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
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
        var calls = ctx.Metrics.Calls(ctx.Range).ToList();
        var lines = calls.GroupBy(c => Label(c.Line)).ToList();
        var byLine = lines.Select(g => (g.Key, g.Sum(c => c.Teu))).ToList();
        var lineCalls = lines.ToDictionary(g => g.Key, g => (double?)g.Count());

        var mix = new ReportDto(
            "tp_mix", "Cơ cấu sản lượng", ctx.Period.Label, "segments", "TEU", KpiRegistry.Number, 0, [], [],
            Groups:
            [
                new SegmentGroupDto("Luồng hàng", "TEU",
                [
                    new("Xuất khẩu", calls.Sum(c => c.ExportTeu)), new("Nhập khẩu", calls.Sum(c => c.ImportTeu)),
                    new("Nội địa", calls.Sum(c => c.DomesticTeu)),
                ]),
                new SegmentGroupDto("Tình trạng", "TEU",
                [
                    new("Có hàng", calls.Sum(c => c.Teu - c.EmptyTeu)), new("Rỗng", calls.Sum(c => c.EmptyTeu)),
                ]),
                new SegmentGroupDto("Kích cỡ", "cont",
                [
                    new("Cont 40'", calls.Sum(c => c.Boxes40)), new("Cont 20'", calls.Sum(c => c.Boxes20)),
                ]),
            ]);

        var calendar = new ReportDto(
            "tp_calendar", "Sản lượng theo ngày", $"{ctx.Period.Label} · TEU/ngày", "calendar", "TEU", KpiRegistry.Number, 0, [], [],
            Calendar: calls.GroupBy(c => c.Date).OrderBy(g => g.Key)
                .Select(g => new CalendarPointDto(g.Key.ToString("yyyy-MM-dd"), Math.Round(g.Sum(c => c.Teu)))).ToList(),
            Note: "Màu ô theo thang Thấp → Cao bên dưới biểu đồ. Chủ nhật thường thấp hơn các ngày trong tuần.");

        return
        [
            MonthlyCompare(ctx, "tp_monthly", "Sản lượng thông qua theo tháng", "teu"),
            mix,
            Ranked("tp_lines", "Sản lượng theo hãng tàu", $"{ctx.Period.Label} · TEU", "TEU", KpiRegistry.Number, 0, byLine,
                tableColumns: [("Lượt tàu", "lượt", KpiRegistry.Number, 0, n => lineCalls.GetValueOrDefault(n))], withShare: true),
            calendar,
            MonthlyCompare(ctx, "tp_calls", "Lượt tàu theo tháng", "vessel_calls"),
        ];
    }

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

        var waterfall = new ReportDto(
            "fn_waterfall", "Từ doanh thu đến lợi nhuận", $"{ctx.Period.Label} · VND", "waterfall", "VND", KpiRegistry.Currency, 1,
            ["Doanh thu", .. costItems.Select(c => c.Name), "Lợi nhuận"],
            [new SeriesDto("Giá trị", "actual",
                [totalRevenue, .. costItems.Select(c => (double?)-c.Value), totalRevenue - cost.Sum(c => c.Value)])]);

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
