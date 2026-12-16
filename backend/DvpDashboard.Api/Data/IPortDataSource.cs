namespace DvpDashboard.Api.Data;

/// <summary>
/// Nguồn dữ liệu cảng. v1 = mock trong bộ nhớ; khi nối dữ liệu thật (TOS/HRM/ERP)
/// chỉ thay phần triển khai interface này, lớp tính KPI và API giữ nguyên.
/// </summary>
public interface IPortDataSource
{
    DateOnly DataStart { get; }
    DateOnly DataEnd { get; }
    int BerthCount { get; }

    IReadOnlyList<VesselCall> VesselCalls { get; }
    IReadOnlyList<CraneShift> CraneShifts { get; }
    IReadOnlyList<YardDay> YardDays { get; }
    IReadOnlyList<GateDay> GateDays { get; }
    IReadOnlyList<EquipmentMonth> Equipment { get; }
    IReadOnlyList<WorkforceMonth> Workforce { get; }
    IReadOnlyList<FinanceMonth> Finance { get; }
    IReadOnlyList<PlanMonth> Plans { get; }
}
