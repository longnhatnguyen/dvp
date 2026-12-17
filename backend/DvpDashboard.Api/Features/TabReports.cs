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
        // ov_profit bỏ ở v1.6: TOS không có chi phí (contract mục 13). Từ v1.7 Tổng quan chỉ có Container và RoRo.
        var reports = new List<ReportDto>();
        if (ctx.Scope.CanView("throughput")) reports.Add(MonthlyCompare(ctx, "ov_teu", "Sản lượng thông qua", "teu"));
        if (ctx.Scope.CanView("roro")) reports.Add(MonthlyCompare(ctx, "ov_roro_units", "Số xe RoRo", "roro_units"));
        return reports;
    }

    public static IReadOnlyList<ReportDto> Throughput(ReportContext ctx)
    {
        var metrics = ctx.Metrics;
        var uncovered = metrics.Covers(ctx.Period.Range) ? null : NotSyncedNote;
        var moves = metrics.Containers(ctx.Slice).ToList();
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
            Calendar: metrics.ContainersByWorkDate(ctx.Period.Range).GroupBy(c => c.WorkDate).OrderBy(g => g.Key)
                .Select(g => new CalendarPointDto(g.Key.ToString("yyyy-MM-dd"), g.Sum(c => c.Teu))).ToList(),
            Note: uncovered ?? "Theo ngày tác nghiệp ở cầu tàu. Số theo tháng ở các thẻ khác gom theo kỳ ghi nhận của chuyến, "
                + "nên chuyến giáp tháng có thể làm tổng lịch lệch tổng tháng.");

        return
        [
            MonthlyCompare(ctx, "tp_monthly", "Sản lượng thông qua", "teu"),
            mix,
            Ranked("tp_lines", "Sản lượng theo hãng khai thác", $"{ctx.Period.Label} · TEU", "TEU", KpiRegistry.Number, 0, byLine,
                tableColumns: [("Lượt tàu", "lượt", KpiRegistry.Number, 0, n => lineCalls.GetValueOrDefault(n))], withShare: true)
                with { Note = uncovered },
            calendar,
            MonthlyCompare(ctx, "tp_calls", "Lượt tàu", "vessel_calls"),
        ];
    }

    /// <summary>Cỡ container luôn có trên báo cáo cơ cấu, kể cả khi bằng 0.</summary>
    private static readonly string[] ContainerSizes = ["2", "4", "L"];

    private const string NotSyncedNote = "Chưa đồng bộ số TOS cho kỳ này.";

    /// <summary>
    /// Module RoRo (contract v1.7 mục 8). Chiều Nhập/Xuất theo tác nghiệp (DS/LD): trên dữ liệu thật trùng hẳn với CargoClass 1/3, nên
    /// "theo chiều" và "theo tác nghiệp" gộp vào một báo cáo <c>rr_mix</c>. Theo hãng trả đủ mọi hãng, giao diện tự gộp Top 5 + "Khác".
    /// </summary>
    public static IReadOnlyList<ReportDto> Roro(ReportContext ctx)
    {
        var metrics = ctx.Metrics;
        var uncovered = metrics.Covers(ctx.Period.Range) ? null : NotSyncedNote;
        var rows = metrics.Roro(ctx.Slice).ToList();
        var directions = RoroDirections.Union(rows.Select(x => x.JobType)).ToList();
        List<SegmentPartDto> ByDirection(Func<RoroFact, double> value) => directions
            .Select(job => (Job: job, Value: rows.Where(x => x.JobType == job).Sum(value)))
            .Where(p => p.Value > 0 || RoroDirections.Contains(p.Job))
            .Select(p => new SegmentPartDto(TosRules.RoroDirectionLabel(p.Job), p.Value))
            .ToList();

        var mix = new ReportDto(
            "rr_mix", "Cơ cấu RoRo theo chiều", $"{ctx.Period.Label} · Nhập = dỡ, Xuất = xếp", "segments", "xe", KpiRegistry.Number, 0, [], [],
            Groups:
            [
                new SegmentGroupDto("Số xe", "xe", ByDirection(x => x.Units)),
                new SegmentGroupDto("Khối lượng", "tấn", ByDirection(x => x.Tonnes)),
            ],
            Note: uncovered);

        var operators = rows.GroupBy(x => Label(x.Operator)).ToList();
        var tonnes = operators.ToDictionary(g => g.Key, g => (double?)g.Sum(x => x.Tonnes));
        var calls = operators.ToDictionary(g => g.Key, g => (double?)g.Select(x => x.ShipKey).Where(k => k.Length > 0).Distinct().Count());
        var byOperator = Ranked("rr_operators", "RoRo theo hãng khai thác", $"{ctx.Period.Label} · xe", "xe", KpiRegistry.Number, 0,
            operators.Select(g => (g.Key, (double)g.Sum(x => x.Units))).ToList(),
            tableColumns:
            [
                ("Khối lượng", "tấn", KpiRegistry.Number, 1, n => tonnes.GetValueOrDefault(n)),
                ("Lượt tàu", "lượt", KpiRegistry.Number, 0, n => calls.GetValueOrDefault(n)),
            ],
            withShare: true) with { Note = uncovered };

        return
        [
            MonthlyCompare(ctx, "rr_units", "Số xe RoRo", "roro_units"),
            MonthlyCompare(ctx, "rr_tonnes", "Khối lượng RoRo", "roro_tonnes"),
            MonthlyCompare(ctx, "rr_calls", "Lượt tàu RoRo", "roro_calls"),
            mix,
            byOperator,
        ];
    }

    /// <summary>Chiều RoRo luôn có trên báo cáo cơ cấu, kể cả khi bằng 0.</summary>
    private static readonly string[] RoroDirections = [TosRules.Discharge, TosRules.Load];

    /// <summary>
    /// Khai thác (contract v1.6 mục 8). Bỏ op_cranes, op_yard, op_equipment: TOS không có cẩu theo dòng, sức chứa bãi, giờ hỏng
    /// thiết bị (mục 13).
    /// </summary>
    public static IReadOnlyList<ReportDto> Operations(ReportContext ctx) =>
    [
        MonthlyCompare(ctx, "op_productivity", "Năng suất giải phóng tàu", "bph"),
        MonthlyStacked(ctx, "op_vessel_time", "Thời gian bình quân 1 lượt tàu ở cảng", "giờ", KpiRegistry.Number, 1,
        [
            ("Làm hàng tại cầu", s => ctx.Metrics.VesselTime(s).AtBerth),
            ("Chờ cầu", s => ctx.Metrics.VesselTime(s).Wait),
        ],
        kpiCode: "port_stay"),
        MonthlyCompare(ctx, "op_occupancy", "Chiếm dụng cầu bến", "berth_occupancy"),
        MonthlyCompare(ctx, "op_dwell", "Thời gian lưu bãi", "dwell_time"),
        MonthlyCompare(ctx, "op_truck", "Thời gian xe qua cảng", "truck_turnaround"),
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
                MonthlyCompare(ctx, "wf_productivity", "Năng suất lao động", "teu_per_worker"),
                MonthlyCompare(ctx, "wf_headcount", "Lao động khối khai thác", "headcount"),
            ];

    /// <summary>Tài chính (contract v1.6 mục 8). Chỉ doanh thu: TOS không có chi phí (mục 13).</summary>
    public static IReadOnlyList<ReportDto> Finance(ReportContext ctx) =>
    [
        MonthlyCompare(ctx, "fn_revenue", "Doanh thu", "revenue"),
        MonthlyCompare(ctx, "fn_unit", "Doanh thu trên mỗi TEU", "revenue_per_teu"),
    ];
}
