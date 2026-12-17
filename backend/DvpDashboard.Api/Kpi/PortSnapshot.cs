using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Data.Tos;

namespace DvpDashboard.Api.Kpi;

/// <summary>Nhóm số TOS đã đồng bộ mà 1 màn cần nạp. Màn không cần nhóm nào thì không truy vấn nhóm đó.</summary>
[Flags]
public enum PortFactKinds
{
    None = 0,
    /// <summary>Container dỡ/xếp theo chuyến: sản lượng, và mẫu số TEU của các KPI chia theo TEU.</summary>
    Containers = 1,
    Roro = 2,
    /// <summary>Chuyến tàu kèm mốc thời gian và tổng nâng hạ: năng suất giải phóng tàu, thời gian tàu, chiếm dụng cầu bến.</summary>
    Vessels = 4,
    Gates = 8,
    Dwell = 16,
    Revenue = 32,
    /// <summary>Chấm công. Chỉ nạp cho người xem mọi phòng (contract v1.6 mục 8, phạm vi own).</summary>
    Staff = 64,
    All = Containers | Roro | Vessels | Gates | Dwell | Revenue | Staff,
}

/// <summary>
/// Số liệu của 1 request: chỉ các nhóm màn cần, chỉ trong <see cref="Window"/>. <see cref="PortMetrics"/> tính trên bản này.
/// Đọc nhóm chưa nạp hoặc khoảng ngoài <see cref="Window"/> là lỗi lập trình và ném ngay, thay vì âm thầm trả 0.
/// </summary>
public sealed class PortSnapshot
{
    private IReadOnlyList<ContainerFact>? _containers;
    private IReadOnlyList<RoroFact>? _roro;
    private IReadOnlyList<VesselFact>? _vessels;
    private IReadOnlyList<GateFact>? _gates;
    private IReadOnlyList<DwellFact>? _dwell;
    private IReadOnlyList<RevenueFact>? _revenue;
    private IReadOnlyList<StaffFact>? _staff;

    private PortSnapshot(DateRange window, DateOnly dataStart, DateOnly reportingEnd, SyncCoverage coverage)
    {
        Window = window;
        DataStart = dataStart;
        ReportingEnd = reportingEnd;
        Coverage = coverage;
    }

    /// <summary>Đầu tháng đầu tiên có thể có số đủ (contract v1.6 mục 8).</summary>
    public DateOnly DataStart { get; }
    /// <summary>Ngày cuối của kỳ báo cáo: ngày cuối đã đồng bộ (contract v1.6 mục 8).</summary>
    public DateOnly ReportingEnd { get; }
    public DateRange Window { get; }
    public SyncCoverage Coverage { get; }

    public IReadOnlyList<ContainerFact> Containers => Loaded(_containers, PortFactKinds.Containers);
    public IReadOnlyList<RoroFact> Roro => Loaded(_roro, PortFactKinds.Roro);
    public IReadOnlyList<VesselFact> Vessels => Loaded(_vessels, PortFactKinds.Vessels);
    public IReadOnlyList<GateFact> Gates => Loaded(_gates, PortFactKinds.Gates);
    public IReadOnlyList<DwellFact> Dwell => Loaded(_dwell, PortFactKinds.Dwell);
    public IReadOnlyList<RevenueFact> Revenue => Loaded(_revenue, PortFactKinds.Revenue);
    public IReadOnlyList<StaffFact> Staff => Loaded(_staff, PortFactKinds.Staff);

    /// <summary>
    /// Cửa sổ dữ liệu: bao của mọi khoảng màn cần (kỳ, kỳ so sánh, ô biểu đồ và kỳ so sánh của chúng, xu hướng 12 tháng của ô KPI),
    /// nới ra trọn tháng để số gom theo kỳ ghi nhận (ngày đầu tháng) không bị cắt. Không nạp gì khác: đổi kỳ thì giao diện gọi lại.
    /// </summary>
    public static DateRange WindowCovering(IEnumerable<DateRange> ranges)
    {
        var list = ranges.ToList();
        var start = list.Min(r => r.Start);
        var end = list.Max(r => r.End);
        return new DateRange(TosRules.MonthOf(start), TosRules.MonthOf(end).AddMonths(1).AddDays(-1));
    }

    /// <summary>
    /// Nạp tuần tự (mỗi nhóm 1 truy vấn ngắn). Chấm công chỉ nạp khi người xem được xem mọi phòng: TOS không có phòng ban nên
    /// không lọc được cho phạm vi "own" (contract v1.6 mục 8). Đây là điểm lọc duy nhất; <see cref="PortMetrics"/> kiểm lại.
    /// </summary>
    public static async Task<PortSnapshot> LoadAsync(
        SyncedFactSource source, DateRange window, DateOnly dataStart, DateOnly reportingEnd, PortFactKinds kinds,
        AccessScope scope, CancellationToken ct)
    {
        var s = new PortSnapshot(window, dataStart, reportingEnd, await source.CoverageAsync(ct));
        if (kinds.HasFlag(PortFactKinds.Containers)) s._containers = await source.ContainersAsync(window, ct);
        if (kinds.HasFlag(PortFactKinds.Roro)) s._roro = await source.RoroAsync(window, ct);
        if (kinds.HasFlag(PortFactKinds.Vessels)) s._vessels = await source.VesselsAsync(window, ct);
        if (kinds.HasFlag(PortFactKinds.Gates)) s._gates = await source.GatesAsync(window, ct);
        if (kinds.HasFlag(PortFactKinds.Dwell)) s._dwell = await source.DwellAsync(window, ct);
        if (kinds.HasFlag(PortFactKinds.Revenue)) s._revenue = await source.RevenueAsync(window, ct);
        if (kinds.HasFlag(PortFactKinds.Staff))
            s._staff = scope.Workforce == WorkforceScope.All ? await source.StaffAsync(window, ct) : [];
        return s;
    }

    /// <summary>Khoảng cần tính phải nằm trong cửa sổ đã nạp; nằm ngoài thì kết quả sẽ thiếu số mà không ai biết.</summary>
    public DateRange Within(DateRange r) =>
        r.Start >= Window.Start && r.End <= Window.End
            ? r
            : throw new InvalidOperationException($"Khoảng {r.Start}–{r.End} nằm ngoài dữ liệu đã nạp {Window.Start}–{Window.End}.");

    private static IReadOnlyList<T> Loaded<T>(IReadOnlyList<T>? rows, PortFactKinds kind) =>
        rows ?? throw new InvalidOperationException($"Màn này chưa khai báo cần nhóm số liệu {kind}.");
}
