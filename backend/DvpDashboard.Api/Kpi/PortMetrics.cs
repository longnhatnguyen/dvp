using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Data;

namespace DvpDashboard.Api.Kpi;

/// <summary>
/// Tính giá trị thực hiện và mục tiêu của mọi KPI trên 1 khoảng ngày bất kỳ, trong phạm vi quyền của 1 người xem.
/// Tạo mới cho từng request (xem <c>DashboardService.Build</c>). Không lộ nguồn dữ liệu ra ngoài:
/// dữ liệu lương chỉ đọc được qua <see cref="Workforce"/>.
/// </summary>
public sealed class PortMetrics(IPortDataSource data, AccessScope scope)
{
    /// <summary>KPI có kế hoạch lấy từ quỹ lương, lao động hoặc giờ tăng ca. Kế hoạch này chỉ có ở cấp cảng.</summary>
    private static readonly HashSet<string> WorkforcePlanKpis = ["headcount", "payroll", "payroll_per_teu", "teu_per_worker", "overtime_hours"];

    public DateOnly DataStart => data.DataStart;
    public DateOnly DataEnd => data.DataEnd;

    public bool HasData(DateRange r) => r.Start <= data.DataEnd && r.End >= data.DataStart;

    public IEnumerable<VesselCall> Calls(DateRange r) => data.VesselCalls.Where(c => r.Contains(c.Date));
    public IEnumerable<CraneShift> Shifts(DateRange r) => data.CraneShifts.Where(c => r.Contains(c.Date));
    public IEnumerable<YardDay> Yard(DateRange r) => data.YardDays.Where(y => r.Contains(y.Date));
    public IEnumerable<GateDay> Gates(DateRange r) => data.GateDays.Where(g => r.Contains(g.Date));
    public IEnumerable<EquipmentMonth> Equipment(DateRange r) => data.Equipment.Where(e => r.Contains(e.Month));

    /// <summary>
    /// Điểm duy nhất đọc dữ liệu nhân sự và lương. Lọc theo quyền ở đây, trước mọi phép tổng hợp:
    /// mọi phòng, chỉ phòng của người xem, hoặc không dòng nào nếu không có quyền.
    /// </summary>
    public IEnumerable<WorkforceMonth> Workforce(DateRange r) => scope.Workforce switch
    {
        WorkforceScope.All => data.Workforce.Where(w => r.Contains(w.Month)),
        WorkforceScope.Own => data.Workforce.Where(w => r.Contains(w.Month) && w.DepartmentCode == scope.DepartmentCode),
        _ => [],
    };

    public IEnumerable<FinanceMonth> Finance(DateRange r) => data.Finance.Where(f => r.Contains(f.Month));
    private IEnumerable<PlanMonth> Plans(DateRange r) => data.Plans.Where(p => r.Contains(p.Month));

    public double? Value(string code, DateRange r)
    {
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
