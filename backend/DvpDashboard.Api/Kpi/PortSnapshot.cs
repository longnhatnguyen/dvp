using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Data;
using DvpDashboard.Api.Data.Tos;

namespace DvpDashboard.Api.Kpi;

/// <summary>Nhóm số liệu 1 màn cần nạp. Màn không cần nhóm nào thì không truy vấn nhóm đó.</summary>
[Flags]
public enum PortFactKinds
{
    None = 0,
    Calls = 1,
    Shifts = 2,
    Yard = 4,
    Gates = 8,
    Equipment = 16,
    Workforce = 32,
    Finance = 64,
    Plans = 128,
    /// <summary>Số TOS đã đồng bộ (container, RoRo). Có nhóm này thì KPI sản lượng đọc số thật thay vì <see cref="Calls"/> mock.</summary>
    Throughput = 256,
    All = Calls | Shifts | Yard | Gates | Equipment | Workforce | Finance | Plans | Throughput,
}

/// <summary>
/// Số liệu của 1 request: chỉ các nhóm màn cần, chỉ trong <see cref="Window"/>, lương đã lọc theo quyền trong truy vấn.
/// <see cref="PortMetrics"/> tính trên bản này. Đọc nhóm chưa nạp hoặc khoảng ngoài <see cref="Window"/> là lỗi lập trình
/// và ném ngay, thay vì âm thầm trả 0.
/// </summary>
public sealed class PortSnapshot
{
    private IReadOnlyList<VesselCall>? _calls;
    private IReadOnlyList<CraneShift>? _shifts;
    private IReadOnlyList<YardDay>? _yard;
    private IReadOnlyList<GateDay>? _gates;
    private IReadOnlyList<EquipmentMonth>? _equipment;
    private IReadOnlyList<WorkforceMonth>? _workforce;
    private IReadOnlyList<FinanceMonth>? _finance;
    private IReadOnlyList<PlanMonth>? _plans;
    private ThroughputData? _throughput;

    private PortSnapshot(IPortDataSource source, DateRange window, DateOnly reportingEnd)
    {
        DataStart = source.DataStart;
        DataEnd = source.DataEnd;
        ReportingEnd = reportingEnd > source.DataEnd ? reportingEnd : source.DataEnd;
        BerthCount = source.BerthCount;
        Window = window;
    }

    public DateOnly DataStart { get; }
    /// <summary>Ngày cuối của số mock. Số mock sau ngày này là "chưa có".</summary>
    public DateOnly DataEnd { get; }
    /// <summary>Ngày cuối của kỳ báo cáo = max(<see cref="DataEnd"/>, ngày cuối đã đồng bộ TOS) (contract v1.5, mục 8).</summary>
    public DateOnly ReportingEnd { get; }
    public int BerthCount { get; }
    public DateRange Window { get; }

    public IReadOnlyList<VesselCall> VesselCalls => Loaded(_calls, PortFactKinds.Calls);
    public IReadOnlyList<CraneShift> CraneShifts => Loaded(_shifts, PortFactKinds.Shifts);
    public IReadOnlyList<YardDay> YardDays => Loaded(_yard, PortFactKinds.Yard);
    public IReadOnlyList<GateDay> GateDays => Loaded(_gates, PortFactKinds.Gates);
    public IReadOnlyList<EquipmentMonth> Equipment => Loaded(_equipment, PortFactKinds.Equipment);
    public IReadOnlyList<WorkforceMonth> Workforce => Loaded(_workforce, PortFactKinds.Workforce);
    public IReadOnlyList<FinanceMonth> Finance => Loaded(_finance, PortFactKinds.Finance);
    public IReadOnlyList<PlanMonth> Plans => Loaded(_plans, PortFactKinds.Plans);
    public ThroughputData Throughput => _throughput ?? throw new InvalidOperationException("Màn này chưa khai báo cần nhóm số liệu Throughput.");

    /// <summary>Màn đã nạp số TOS: KPI sản lượng tính từ số thật.</summary>
    public bool HasThroughput => _throughput is not null;

    /// <summary>
    /// Cửa sổ dữ liệu của 1 kỳ: trọn năm của kỳ (biểu đồ theo tháng, kế hoạch) và năm trước đó
    /// (so cùng kỳ, xu hướng 12 tháng của ô KPI).
    /// </summary>
    public static DateRange WindowFor(Period period) =>
        new(new DateOnly(period.Year - 1, 1, 1), new DateOnly(period.Year, 12, 31));

    /// <summary>Nạp tuần tự (mỗi nhóm 1 truy vấn ngắn). Lương đi qua <see cref="IPortDataSource.GetWorkforceAsync"/>, lọc theo quyền.</summary>
    public static async Task<PortSnapshot> LoadAsync(
        IPortDataSource source, ThroughputSource throughput, DateRange window, DateOnly reportingEnd, PortFactKinds kinds,
        AccessScope scope, CancellationToken ct)
    {
        var s = new PortSnapshot(source, window, reportingEnd);
        if (kinds.HasFlag(PortFactKinds.Calls)) s._calls = await source.GetVesselCallsAsync(window, ct);
        if (kinds.HasFlag(PortFactKinds.Shifts)) s._shifts = await source.GetCraneShiftsAsync(window, ct);
        if (kinds.HasFlag(PortFactKinds.Yard)) s._yard = await source.GetYardDaysAsync(window, ct);
        if (kinds.HasFlag(PortFactKinds.Gates)) s._gates = await source.GetGateDaysAsync(window, ct);
        if (kinds.HasFlag(PortFactKinds.Equipment)) s._equipment = await source.GetEquipmentAsync(window, ct);
        if (kinds.HasFlag(PortFactKinds.Workforce)) s._workforce = await source.GetWorkforceAsync(window, scope, ct);
        if (kinds.HasFlag(PortFactKinds.Finance)) s._finance = await source.GetFinanceAsync(window, ct);
        if (kinds.HasFlag(PortFactKinds.Plans)) s._plans = await source.GetPlansAsync(window, ct);
        if (kinds.HasFlag(PortFactKinds.Throughput)) s._throughput = await throughput.LoadAsync(window, ct);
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
