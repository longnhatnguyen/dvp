using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Reporting.Public;
using static DvpDashboard.Api.Modules.Reporting.Public.ReportFactory;

namespace DvpDashboard.Api.Modules.Reporting;

/// <summary>
/// Báo cáo chưa dựng của một màn: id (khoá quyền, contract v1.9 mục 4.1) và cách dựng. <see cref="DashboardService"/> lọc theo quyền
/// trên id rồi mới gọi <see cref="Build"/>, nên báo cáo ngoài quyền không bao giờ được tính.
/// </summary>
public sealed record ReportSpec(string Id, Func<string, ReportDto> Build);

/// <summary>
/// Danh sách báo cáo của từng tab. Thêm/bớt báo cáo chỉ sửa ở đây, kèm nút trong <see cref="PermissionCatalog"/> (không có nút thì không ai
/// thấy). Mỗi hàm chỉ khai báo, không tính gì: phần tính chung của nhiều báo cáo để trong <see cref="Lazy{T}"/>.
/// <c>kpiCode</c> đặt cho báo cáo chi tiết đúng một KPI, để giao diện nhảy từ ô KPI hoặc cảnh báo tới đúng thẻ.
/// </summary>
public static class TabReports
{
    /// <summary>ov_profit bỏ ở v1.6: TOS không có chi phí (contract mục 13). Từ v1.7 Tổng quan chỉ có Container và RoRo.</summary>
    public static IReadOnlyList<ReportSpec> Overview(ReportContext ctx) =>
    [
        new("ov_teu", id => MonthlyCompare(ctx, id, "Sản lượng thông qua", "teu")),
        new("ov_roro_units", id => MonthlyCompare(ctx, id, "Số xe RoRo", "roro_units")),
    ];

    public static IReadOnlyList<ReportSpec> Throughput(ReportContext ctx)
    {
        var metrics = ctx.Metrics;
        var uncovered = new Lazy<string?>(() => metrics.Covers(ctx.Period.Range) ? null : NotSyncedNote);
        var moves = new Lazy<List<ContainerFact>>(() => metrics.Containers(ctx.Slice).ToList());
        double Teu(Func<ContainerFact, bool> where) => moves.Value.Where(where).Sum(c => c.Teu);

        ReportDto Mix(string id) => new(
            id, "Cơ cấu sản lượng", ctx.Period.Label, "segments", "TEU", KpiRegistry.Number, 0, [], [],
            Groups:
            [
                new SegmentGroupDto("Tác nghiệp", "TEU",
                [
                    new("Dỡ", Teu(c => c.JobType == TosRules.Discharge)), new("Xếp", Teu(c => c.JobType == TosRules.Load)),
                ]),
                new SegmentGroupDto("Tình trạng", "TEU", [new("Có hàng", Teu(c => !c.IsEmpty)), new("Rỗng", Teu(c => c.IsEmpty))]),
                new SegmentGroupDto("Kích cỡ", "cont",
                    ContainerSizes.Union(moves.Value.Select(c => c.Size))
                        .Select(size => new SegmentPartDto(TosRules.SizeLabel(size), moves.Value.Where(c => c.Size == size).Sum(c => c.Boxes)))
                        .Where(p => p.Value > 0 || p.Name is "20'" or "40'")
                        .ToList()),
            ],
            Note: uncovered.Value);

        ReportDto Lines(string id)
        {
            var lines = moves.Value.GroupBy(c => Label(c.Operator)).ToList();
            var byLine = lines.Select(g => (g.Key, (double)g.Sum(c => c.Teu))).ToList();
            var lineCalls = lines.ToDictionary(g => g.Key, g => (double?)g.Select(c => c.ShipKey).Where(k => k.Length > 0).Distinct().Count());
            return Ranked(id, "Sản lượng theo hãng khai thác", $"{ctx.Period.Label} · TEU", "TEU", KpiRegistry.Number, 0, byLine,
                    tableColumns: [("Lượt tàu", "lượt", KpiRegistry.Number, 0, n => lineCalls.GetValueOrDefault(n))], withShare: true)
                with { Note = uncovered.Value };
        }

        ReportDto Calendar(string id) => new(
            id, "Sản lượng theo ngày", $"{ctx.Period.Label} · TEU/ngày", "calendar", "TEU", KpiRegistry.Number, 0, [], [],
            Calendar: metrics.ContainersByWorkDate(ctx.Period.Range).GroupBy(c => c.WorkDate).OrderBy(g => g.Key)
                .Select(g => new CalendarPointDto(g.Key.ToString("yyyy-MM-dd"), g.Sum(c => c.Teu))).ToList(),
            Note: uncovered.Value ?? "Theo ngày tác nghiệp ở cầu tàu. Số theo tháng ở các thẻ khác gom theo kỳ ghi nhận của chuyến, "
                + "nên chuyến giáp tháng có thể làm tổng lịch lệch tổng tháng.");

        return
        [
            new("tp_monthly", id => MonthlyCompare(ctx, id, "Sản lượng thông qua", "teu")),
            new("tp_mix", Mix),
            new("tp_lines", Lines),
            new("tp_calendar", Calendar),
            new("tp_calls", id => MonthlyCompare(ctx, id, "Lượt tàu", "vessel_calls")),
        ];
    }

    /// <summary>Cỡ container luôn có trên báo cáo cơ cấu, kể cả khi bằng 0.</summary>
    private static readonly string[] ContainerSizes = ["2", "4", "L"];

    private const string NotSyncedNote = "Chưa đồng bộ số TOS cho kỳ này.";

    /// <summary>
    /// Module RoRo (contract v1.7 mục 8). Chiều Nhập/Xuất theo tác nghiệp (DS/LD): trên dữ liệu thật trùng hẳn với CargoClass 1/3, nên
    /// "theo chiều" và "theo tác nghiệp" gộp vào một báo cáo <c>rr_mix</c>. Theo hãng trả đủ mọi hãng, giao diện tự gộp Top 5 + "Khác".
    /// </summary>
    public static IReadOnlyList<ReportSpec> Roro(ReportContext ctx)
    {
        var metrics = ctx.Metrics;
        var uncovered = new Lazy<string?>(() => metrics.Covers(ctx.Period.Range) ? null : NotSyncedNote);
        var rows = new Lazy<List<RoroFact>>(() => metrics.Roro(ctx.Slice).ToList());

        ReportDto Mix(string id)
        {
            var directions = RoroDirections.Union(rows.Value.Select(x => x.JobType)).ToList();
            List<SegmentPartDto> ByDirection(Func<RoroFact, double> value) => directions
                .Select(job => (Job: job, Value: rows.Value.Where(x => x.JobType == job).Sum(value)))
                .Where(p => p.Value > 0 || RoroDirections.Contains(p.Job))
                .Select(p => new SegmentPartDto(TosRules.RoroDirectionLabel(p.Job), p.Value))
                .ToList();
            return new ReportDto(
                id, "Cơ cấu RoRo theo chiều", $"{ctx.Period.Label} · Nhập = dỡ, Xuất = xếp", "segments", "xe", KpiRegistry.Number, 0, [], [],
                Groups:
                [
                    new SegmentGroupDto("Số xe", "xe", ByDirection(x => x.Units)),
                    new SegmentGroupDto("Khối lượng", "tấn", ByDirection(x => x.Tonnes)),
                ],
                Note: uncovered.Value);
        }

        ReportDto Operators(string id)
        {
            var operators = rows.Value.GroupBy(x => Label(x.Operator)).ToList();
            var tonnes = operators.ToDictionary(g => g.Key, g => (double?)g.Sum(x => x.Tonnes));
            var calls = operators.ToDictionary(g => g.Key, g => (double?)g.Select(x => x.ShipKey).Where(k => k.Length > 0).Distinct().Count());
            return Ranked(id, "RoRo theo hãng khai thác", $"{ctx.Period.Label} · xe", "xe", KpiRegistry.Number, 0,
                operators.Select(g => (g.Key, (double)g.Sum(x => x.Units))).ToList(),
                tableColumns:
                [
                    ("Khối lượng", "tấn", KpiRegistry.Number, 1, n => tonnes.GetValueOrDefault(n)),
                    ("Lượt tàu", "lượt", KpiRegistry.Number, 0, n => calls.GetValueOrDefault(n)),
                ],
                withShare: true) with { Note = uncovered.Value };
        }

        return
        [
            new("rr_units", id => MonthlyCompare(ctx, id, "Số xe RoRo", "roro_units")),
            new("rr_tonnes", id => MonthlyCompare(ctx, id, "Khối lượng RoRo", "roro_tonnes")),
            new("rr_calls", id => MonthlyCompare(ctx, id, "Lượt tàu RoRo", "roro_calls")),
            new("rr_mix", Mix),
            new("rr_operators", Operators),
        ];
    }

    /// <summary>Chiều RoRo luôn có trên báo cáo cơ cấu, kể cả khi bằng 0.</summary>
    private static readonly string[] RoroDirections = [TosRules.Discharge, TosRules.Load];

    /// <summary>
    /// Khai thác (contract v1.6 mục 8). Bỏ op_cranes, op_yard, op_equipment: TOS không có cẩu theo dòng, sức chứa bãi, giờ hỏng
    /// thiết bị (mục 13).
    /// </summary>
    public static IReadOnlyList<ReportSpec> Operations(ReportContext ctx) =>
    [
        new("op_productivity", id => MonthlyCompare(ctx, id, "Năng suất giải phóng tàu", "bph")),
        new("op_vessel_time", id => MonthlyStacked(ctx, id, "Thời gian bình quân 1 lượt tàu ở cảng", "giờ", KpiRegistry.Number, 1,
        [
            ("Làm hàng tại cầu", s => ctx.Metrics.VesselTime(s).AtBerth),
            ("Chờ cầu", s => ctx.Metrics.VesselTime(s).Wait),
        ],
        kpiCode: "port_stay")),
        new("op_occupancy", id => MonthlyCompare(ctx, id, "Chiếm dụng cầu bến", "berth_occupancy")),
        new("op_dwell", id => MonthlyCompare(ctx, id, "Thời gian lưu bãi", "dwell_time")),
        new("op_truck", id => MonthlyCompare(ctx, id, "Thời gian xe qua cảng", "truck_turnaround")),
    ];

    /// <summary>
    /// Nhân sự (contract v1.6 mục 8). Phạm vi "own" không có báo cáo nào, kể cả khi có mã view: chấm công TOS không có phòng ban.
    /// Bỏ báo cáo lương và tăng ca: TOS không có (mục 13).
    /// </summary>
    public static IReadOnlyList<ReportSpec> Workforce(ReportContext ctx) =>
        ctx.Scope.Workforce != WorkforceScope.All
            ? []
            :
            [
                new("wf_productivity", id => MonthlyCompare(ctx, id, "Năng suất lao động", "teu_per_worker")),
                new("wf_headcount", id => MonthlyCompare(ctx, id, "Lao động khối khai thác", "headcount")),
            ];

    /// <summary>Tài chính (contract v1.6 mục 8). Chỉ doanh thu: TOS không có chi phí (mục 13).</summary>
    public static IReadOnlyList<ReportSpec> Finance(ReportContext ctx) =>
    [
        new("fn_revenue", id => MonthlyCompare(ctx, id, "Doanh thu", "revenue")),
        new("fn_unit", id => MonthlyCompare(ctx, id, "Doanh thu trên mỗi TEU", "revenue_per_teu")),
    ];
}
