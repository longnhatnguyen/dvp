using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Kpi;

namespace DvpDashboard.Api.Data;

/// <summary>
/// Nguồn dữ liệu cảng. Mặc định là SQL Server (<see cref="EfPortDataSource"/>); bản mock trong bộ nhớ cùng interface để so đối chứng.
/// Khi nối dữ liệu thật (TOS/HRM/ERP) chỉ thay phần triển khai interface này, lớp tính KPI và API giữ nguyên.
/// Danh mục (khoảng dữ liệu, số cầu, phòng ban) nhỏ và ít đổi nên đọc đồng bộ; số liệu đọc theo khoảng ngày.
/// Mọi list trả về theo thứ tự ghi nhận: lớp tính KPI cộng số thực theo thứ tự này.
/// </summary>
public interface IPortDataSource
{
    DateOnly DataStart { get; }
    DateOnly DataEnd { get; }
    int BerthCount { get; }

    /// <summary>Danh mục phòng/đội (sau này lấy từ HRM). Mã khớp với <see cref="WorkforceMonth.DepartmentCode"/>.</summary>
    IReadOnlyList<Department> Departments { get; }

    Task<IReadOnlyList<VesselCall>> GetVesselCallsAsync(DateRange range, CancellationToken ct = default);
    Task<IReadOnlyList<CraneShift>> GetCraneShiftsAsync(DateRange range, CancellationToken ct = default);
    Task<IReadOnlyList<YardDay>> GetYardDaysAsync(DateRange range, CancellationToken ct = default);
    Task<IReadOnlyList<GateDay>> GetGateDaysAsync(DateRange range, CancellationToken ct = default);
    /// <summary>Các tháng có ngày đầu tháng nằm trong khoảng. Tương tự cho lao động, tài chính, kế hoạch.</summary>
    Task<IReadOnlyList<EquipmentMonth>> GetEquipmentAsync(DateRange range, CancellationToken ct = default);

    /// <summary>
    /// Lương và lao động, đã lọc theo quyền ngay trong truy vấn: mọi phòng, chỉ phòng của người xem,
    /// hoặc rỗng (không truy vấn) nếu không có quyền. Phòng ngoài phạm vi không bao giờ được đọc ra.
    /// </summary>
    Task<IReadOnlyList<WorkforceMonth>> GetWorkforceAsync(DateRange range, AccessScope scope, CancellationToken ct = default);

    Task<IReadOnlyList<FinanceMonth>> GetFinanceAsync(DateRange range, CancellationToken ct = default);
    Task<IReadOnlyList<PlanMonth>> GetPlansAsync(DateRange range, CancellationToken ct = default);
}
