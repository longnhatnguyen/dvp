using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Data;
using DvpDashboard.Api.Data.Tos;

namespace DvpDashboard.Api.Kpi;

/// <summary>
/// Tính giá trị thực hiện và mục tiêu của mọi KPI trên 1 khoảng ngày bất kỳ, trong phạm vi quyền của 1 người xem.
/// Tạo mới cho từng request trên số liệu đã nạp cho kỳ đó (<see cref="PortSnapshot"/>). Không lộ nguồn dữ liệu ra ngoài:
/// dữ liệu lương chỉ đọc được qua <see cref="Workforce"/>.
/// </summary>
public sealed class PortMetrics(PortSnapshot data, AccessScope scope)
{
    /// <summary>KPI có kế hoạch lấy từ quỹ lương, lao động hoặc giờ tăng ca. Kế hoạch này chỉ có ở cấp cảng.</summary>
    private static readonly HashSet<string> WorkforcePlanKpis = ["headcount", "payroll", "payroll_per_teu", "teu_per_worker", "overtime_hours"];

    /// <summary>
    /// KPI đọc số TOS đã đồng bộ khi màn có nạp nhóm <see cref="PortFactKinds.Throughput"/> (contract mục 8, nguồn số).
    /// KPI chia theo TEU ở màn khác (payroll_per_teu, revenue_per_teu...) cố ý KHÔNG nằm đây: tử số của chúng còn là mock,
    /// lấy TEU thật làm mẫu số sẽ ra một con số không thuộc nguồn nào.
    /// </summary>
    public static readonly IReadOnlySet<string> SyncedKpis = new HashSet<string>(StringComparer.Ordinal)
        { "teu", "vessel_calls", "boxes", "teu_per_call", "empty_ratio" };

    public const string SourceTos = "tos";
    public const string SourceMock = "mock";

    public DateOnly DataStart => data.DataStart;
    public DateOnly DataEnd => data.DataEnd;
    public DateOnly ReportingEnd => data.ReportingEnd;

    public bool HasData(DateRange r) => r.Start <= data.DataEnd && r.End >= data.DataStart;

    public IEnumerable<VesselCall> Calls(DateRange r) => In(data.VesselCalls, r, c => c.Date);
    public IEnumerable<CraneShift> Shifts(DateRange r) => In(data.CraneShifts, r, s => s.Date);
    public IEnumerable<YardDay> Yard(DateRange r) => In(data.YardDays, r, y => y.Date);
    public IEnumerable<GateDay> Gates(DateRange r) => In(data.GateDays, r, g => g.Date);
    public IEnumerable<EquipmentMonth> Equipment(DateRange r) => In(data.Equipment, r, e => e.Month);

    /// <summary>
    /// Điểm duy nhất đọc dữ liệu nhân sự và lương. Lọc theo quyền ở đây, trước mọi phép tổng hợp:
    /// mọi phòng, chỉ phòng của người xem, hoặc không dòng nào nếu không có quyền.
    /// Nguồn dữ liệu đã lọc trong truy vấn (<see cref="IPortDataSource.GetWorkforceAsync"/>); lọc lại ở đây
    /// để snapshot nạp sai phạm vi cũng không làm lộ lương phòng khác.
    /// </summary>
    public IEnumerable<WorkforceMonth> Workforce(DateRange r) => scope.Workforce switch
    {
        WorkforceScope.All => In(data.Workforce, r, w => w.Month),
        WorkforceScope.Own => In(data.Workforce, r, w => w.Month).Where(w => w.DepartmentCode == scope.DepartmentCode),
        _ => [],
    };

    public IEnumerable<FinanceMonth> Finance(DateRange r) => In(data.Finance, r, f => f.Month);

    /// <summary>Số TOS đã nạp cho màn này không.</summary>
    public bool HasSyncedThroughput => data.HasThroughput;

    /// <summary>
    /// Các lần đồng bộ thành công phủ trọn khoảng này chưa, tính tới <see cref="ReportingEnd"/> (tháng đang chạy chỉ cần phủ tới đó).
    /// Chưa thì số TOS là "chưa có" (null), không phải 0.
    /// </summary>
    public bool SyncCovers(DateRange r) =>
        r.Start <= ReportingEnd && data.Throughput.Covers(r.End > ReportingEnd ? r with { End = ReportingEnd } : r);

    /// <summary>Nguồn của giá trị KPI: số TOS hay mock.</summary>
    public string SourceOf(string code) => data.HasThroughput && SyncedKpis.Contains(code) ? SourceTos : SourceMock;

    /// <summary>Container dỡ/xếp (sản lượng thông qua) có kỳ ghi nhận trong khoảng.</summary>
    public IEnumerable<ContainerFact> Containers(DateRange r) => In(data.Throughput.Containers, r, c => c.Month).Where(c => c.IsThroughput);

    /// <summary>Container dỡ/xếp theo ngày tác nghiệp (lịch theo ngày), không theo kỳ ghi nhận.</summary>
    public IEnumerable<ContainerFact> ContainersByWorkDate(DateRange r) =>
        In(data.Throughput.Containers, r, c => c.WorkDate).Where(c => c.IsThroughput);

    /// <summary>RoRo có kỳ ghi nhận trong khoảng.</summary>
    public IEnumerable<RoroFact> Roro(DateRange r) => In(data.Throughput.Roro, r, x => x.Month);
    private IEnumerable<PlanMonth> Plans(DateRange r) => In(data.Plans, r, p => p.Month);

    public double? Value(string code, DateRange r)
    {
        // Số TOS kiểm trước: kỳ sau ngày cuối của mock (vd tháng 12/2026) vẫn có số thật nếu đã đồng bộ.
        if (SourceOf(code) == SourceTos) return SyncedValue(code, r);
        if (!HasData(r)) return null;
        return code switch
        {
            "teu" => Teu(r),
            "vessel_calls" => Calls(r).Count(),
            "boxes" => Calls(r).Sum(c => c.Boxes),
            "teu_per_call" => Div(Teu(r), Calls(r).Count()),
            "empty_ratio" => Pct(Calls(r).Sum(c => c.EmptyTeu), Teu(r)),
            "gcr" => Div(Shifts(r).Sum(s => s.Moves), Shifts(r).Sum(s => s.Hours)),
            "bph" => Div(Calls(r).Sum(c => c.Moves), Calls(r).Sum(c => c.BerthHours)),
            "port_stay" => Avg(Calls(r).Select(c => c.WaitHours + c.BerthHours + c.OtherHours)),
            "berth_occupancy" => Pct(Calls(r).Sum(c => c.BerthHours), data.BerthCount * 24.0 * DaysWithData(r)),
            "yard_occupancy" => Pct(Yard(r).Sum(y => y.UsedTeu), Yard(r).Sum(y => y.CapacityTeu)),
            "dwell_time" => Avg(Gates(r).Select(g => g.DwellDays)),
            "truck_turnaround" => Div(Gates(r).Sum(g => g.TurnaroundMinutes * g.Trucks), Gates(r).Sum(g => g.Trucks)),
            "equipment_availability" => Div(Equipment(r).Sum(e => e.AvailabilityPct * e.Units), Equipment(r).Sum(e => e.Units)),
            "headcount" => AvgHeadcount(r),
            "payroll" => Payroll(r),
            "avg_income" => Div(Payroll(r), Workforce(r).Sum(w => w.Headcount)),
            "payroll_per_teu" => Div(Payroll(r), Teu(r)),
            "teu_per_worker" => Div(Teu(r), AvgHeadcount(r) ?? 0),
            "overtime_hours" => Workforce(r).Sum(w => w.OvertimeHours),
            "revenue" => Revenue(r),
            "cost" => Cost(r),
            "profit" => Revenue(r) - Cost(r),
            "margin" => Pct(Revenue(r) - Cost(r), Revenue(r)),
            "revenue_per_teu" => Div(Revenue(r), Teu(r)),
            "cost_per_teu" => Div(Cost(r), Teu(r)),
            _ => throw new ArgumentOutOfRangeException(nameof(code), code, "KPI không tồn tại"),
        };
    }

    /// <summary>Mục tiêu của KPI trên khoảng ngày: chỉ tiêu cố định hoặc cộng dồn kế hoạch các tháng.</summary>
    public double? Target(string code, DateRange r)
    {
        var def = KpiRegistry.Get(code);
        if (def.TargetKind == TargetKind.Fixed) return def.FixedTarget;
        if (def.TargetKind == TargetKind.None) return null;
        // Người chỉ xem phòng mình không so với kế hoạch toàn cảng: vừa sai đối tượng so sánh, vừa lộ quỹ lương toàn cảng.
        if (WorkforcePlanKpis.Contains(code) && scope.Workforce != WorkforceScope.All) return null;

        var plans = Plans(r).ToList();
        if (plans.Count == 0) return null;
        double teu = plans.Sum(p => p.Teu), revenue = plans.Sum(p => p.Revenue), cost = plans.Sum(p => p.Cost);
        double payroll = plans.Sum(p => p.Payroll), headcount = plans.Average(p => p.Headcount);
        return code switch
        {
            "teu" => teu,
            "vessel_calls" => plans.Sum(p => p.VesselCalls),
            "headcount" => headcount,
            "payroll" => payroll,
            "payroll_per_teu" => Div(payroll, teu),
            "teu_per_worker" => Div(teu, headcount),
            "overtime_hours" => plans.Sum(p => p.OvertimeHours),
            "revenue" => revenue,
            "cost" => cost,
            "profit" => revenue - cost,
            "margin" => Pct(revenue - cost, revenue),
            "revenue_per_teu" => Div(revenue, teu),
            "cost_per_teu" => Div(cost, teu),
            _ => null,
        };
    }

    /// <summary>KPI sản lượng từ số TOS, gom theo kỳ ghi nhận của chuyến (contract mục 12.2, 12.3).</summary>
    private double? SyncedValue(string code, DateRange r)
    {
        if (!SyncCovers(r)) return null;
        var moves = Containers(r).ToList();
        double teu = moves.Sum(c => c.Teu);
        var calls = moves.Select(c => c.ShipKey).Where(k => k.Length > 0).Distinct().Count();
        return code switch
        {
            "teu" => teu,
            "vessel_calls" => calls,
            "boxes" => moves.Sum(c => c.Boxes),
            "teu_per_call" => Div(teu, calls),
            "empty_ratio" => Pct(moves.Where(c => c.IsEmpty).Sum(c => c.Teu), teu),
            _ => throw new ArgumentOutOfRangeException(nameof(code), code, "KPI không đọc từ TOS"),
        };
    }

    /// <summary>Kiểm khoảng ngay khi gọi (không đợi lúc duyệt), rồi lọc theo ngày/tháng.</summary>
    private IEnumerable<T> In<T>(IReadOnlyList<T> rows, DateRange r, Func<T, DateOnly> date)
    {
        var range = data.Within(r);
        return rows.Where(x => range.Contains(date(x)));
    }

    private double Teu(DateRange r) => Calls(r).Sum(c => c.Teu);
    private double Payroll(DateRange r) => Workforce(r).Sum(w => w.TotalPay);
    private double Revenue(DateRange r) => Finance(r).Sum(f => f.TotalRevenue);
    private double Cost(DateRange r) => Finance(r).Sum(f => f.TotalCost);

    private double? AvgHeadcount(DateRange r)
    {
        var months = Workforce(r).GroupBy(w => w.Month).Select(g => (double)g.Sum(w => w.Headcount)).ToList();
        return months.Count == 0 ? null : months.Average();
    }

    private int DaysWithData(DateRange r)
    {
        var start = r.Start < data.DataStart ? data.DataStart : r.Start;
        var end = r.End > data.DataEnd ? data.DataEnd : r.End;
        return end.DayNumber - start.DayNumber + 1;
    }

    /// <summary>
    /// Chia an toàn: mẫu số bằng 0 hoặc kết quả không hữu hạn thì trả null.
    /// Dữ liệu thật sẽ có ca cẩu 0 giờ, khu bãi sức chứa 0, phòng 0 người. NaN hay ∞ lọt vào JSON sẽ làm hỏng cả tab (500).
    /// </summary>
    public static double? Div(double a, double b) => b == 0 || !double.IsFinite(a / b) ? null : a / b;
    public static double? Pct(double a, double b) => Div(a, b) * 100;

    private static double? Avg(IEnumerable<double> xs)
    {
        var list = xs.ToList();
        return list.Count == 0 ? null : list.Average();
    }
}
