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
        // ov_profit bỏ ở v1.6: TOS không có chi phí (contract mục 13).
        return ctx.Scope.CanView("throughput") ? [MonthlyCompare(ctx, "ov_teu", "Sản lượng thông qua theo tháng", "teu")] : [];
    }

    public static IReadOnlyList<ReportDto> Throughput(ReportContext ctx)
    {
        var metrics = ctx.Metrics;
        var uncovered = metrics.Covers(ctx.Range) ? null : NotSyncedNote;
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

    /// <summary>RoRo theo tháng (kỳ ghi nhận), chồng theo CargoClass. Tháng chưa phủ đồng bộ là trống, không phải 0 (<see cref="MonthlyStacked"/>).</summary>
    private static ReportDto RoroMonthly(ReportContext ctx, string id, string title, string unit, int decimals, Func<RoroFact, double> value)
    {
        var year = new DateRange(ctx.YearMonths[0].Start, ctx.YearMonths[^1].End);
        var classes = RoroClasses.Union(ctx.Metrics.Roro(year).Select(x => x.CargoClass)).ToList();
        return MonthlyStacked(ctx, id, title, unit, KpiRegistry.Number, decimals,
            classes.Select(cls => (TosRules.RoroClassLabel(cls),
                (Func<DateRange, double?>)(m => ctx.Metrics.Roro(m).Where(x => x.CargoClass == cls).Sum(value))))
                .ToList());
    }

    /// <summary>
    /// Khai thác (contract v1.6 mục 8). Bỏ op_cranes, op_yard, op_equipment: TOS không có cẩu theo dòng, sức chứa bãi, giờ hỏng
    /// thiết bị (mục 13).
    /// </summary>
    public static IReadOnlyList<ReportDto> Operations(ReportContext ctx) =>
    [
        MonthlyCompare(ctx, "op_productivity", "Năng suất giải phóng tàu theo tháng", "bph"),
        MonthlyStacked(ctx, "op_vessel_time", "Thời gian bình quân 1 lượt tàu ở cảng", "giờ", KpiRegistry.Number, 1,
        [
            ("Làm hàng tại cầu", m => ctx.Metrics.VesselTime(m).AtBerth),
            ("Chờ cầu", m => ctx.Metrics.VesselTime(m).Wait),
        ],
        kpiCode: "port_stay"),
        MonthlyCompare(ctx, "op_occupancy", "Chiếm dụng cầu bến theo tháng", "berth_occupancy"),
        MonthlyCompare(ctx, "op_dwell", "Thời gian lưu bãi theo tháng", "dwell_time"),
        MonthlyCompare(ctx, "op_truck", "Thời gian xe qua cảng theo tháng", "truck_turnaround"),
    ];

    /// <summary>
    /// Nhân sự (contract v1.6 mục 8). Phạm vi "own" không có báo cáo nào: chấm công TOS không có phòng ban. Bỏ báo cáo lương và
    /// tăng ca: TOS không có (mục 13).
    /// </summary>
    public static IReadOnlyList<ReportDto> Workforce(ReportContext ctx) =>
        ctx.Scope.Workforce != WorkforceScope.All
            ? []
            :
            [
                MonthlyCompare(ctx, "wf_productivity", "Năng suất lao động theo tháng", "teu_per_worker"),
                MonthlyCompare(ctx, "wf_headcount", "Lao động khối khai thác theo tháng", "headcount"),
            ];

    /// <summary>Tài chính (contract v1.6 mục 8). Chỉ doanh thu: TOS không có chi phí (mục 13).</summary>
    public static IReadOnlyList<ReportDto> Finance(ReportContext ctx) =>
    [
        MonthlyCompare(ctx, "fn_revenue", "Doanh thu theo tháng", "revenue"),
        MonthlyCompare(ctx, "fn_unit", "Doanh thu trên mỗi TEU theo tháng", "revenue_per_teu"),
    ];
}
