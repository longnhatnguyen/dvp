namespace DvpDashboard.Api.Data;

/// <summary>Một lượt tàu làm hàng (ghi nhận theo ngày tàu cập cầu).</summary>
public sealed record VesselCall(
    DateOnly Date,
    string Line,
    string Berth,
    int Cranes,
    int Boxes20,
    int Boxes40,
    int Moves,
    double ExportTeu,
    double ImportTeu,
    double DomesticTeu,
    double EmptyTeu,
    double WaitHours,
    double BerthHours,
    double OtherHours)
{
    public double Teu => Boxes20 + 2 * Boxes40;
    public int Boxes => Boxes20 + Boxes40;
}

/// <summary>Sản lượng và giờ làm việc của 1 cẩu bờ trong 1 ngày.</summary>
public sealed record CraneShift(DateOnly Date, string Crane, int Moves, double Hours);

/// <summary>Chiếm dụng 1 khu bãi trong 1 ngày.</summary>
public sealed record YardDay(DateOnly Date, string Block, double CapacityTeu, double UsedTeu);

/// <summary>Hoạt động cổng và lưu bãi trong 1 ngày.</summary>
public sealed record GateDay(DateOnly Date, int Trucks, double TurnaroundMinutes, double DwellDays);

/// <summary>Mức sẵn sàng của 1 loại thiết bị trong 1 tháng (Month = ngày đầu tháng).</summary>
public sealed record EquipmentMonth(DateOnly Month, string Type, int Units, double AvailabilityPct);

/// <summary>Cầu bến. Số cầu là mẫu số của KPI chiếm dụng cầu bến.</summary>
public sealed record Berth(string Name);

/// <summary>Phòng/đội. Mã dùng để phân quyền "chỉ phòng mình"; tên chỉ để hiển thị.</summary>
public sealed record Department(string Code, string Name);

/// <summary>Lao động và quỹ lương tổng hợp của 1 phòng/đội trong 1 tháng.</summary>
public sealed record WorkforceMonth(
    DateOnly Month,
    string DepartmentCode,
    string Department,
    int Headcount,
    double BasicPay,
    double OutputPay,
    double OvertimePay,
    double Allowance,
    double OvertimeHours)
{
    public double TotalPay => BasicPay + OutputPay + OvertimePay + Allowance;
}

/// <summary>Doanh thu và chi phí theo khoản mục trong 1 tháng (VND).</summary>
public sealed record FinanceMonth(
    DateOnly Month,
    IReadOnlyDictionary<string, double> Revenue,
    IReadOnlyDictionary<string, double> Cost)
{
    public double TotalRevenue => Revenue.Values.Sum();
    public double TotalCost => Cost.Values.Sum();
}

/// <summary>Kế hoạch tháng.</summary>
public sealed record PlanMonth(
    DateOnly Month,
    double Teu,
    double VesselCalls,
    double Revenue,
    double Cost,
    double Payroll,
    double Headcount,
    double OvertimeHours);
