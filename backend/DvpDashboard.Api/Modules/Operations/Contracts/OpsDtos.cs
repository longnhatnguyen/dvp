using DvpDashboard.Api.Modules.Ingestion.Contracts;
using DvpDashboard.Api.Modules.Reporting.Public;

namespace DvpDashboard.Api.Modules.Operations.Contracts;

/// <summary>
/// Chế độ Hiện tại của 2 module Điều hành (contract v1.19 mục 20.4). <c>AsOf</c>: giờ lần đồng bộ thành công gần nhất, giờ Việt Nam
/// (<c>+07:00</c>); null khi chưa đồng bộ (mọi số null, mảng rỗng). <c>Vessels</c>, <c>Trucks</c> null khi người xem thiếu mã view của khối đó.
/// </summary>
public sealed record LiveDto(
    string Tab,
    string? AsOf,
    string? LastSyncAt,
    IReadOnlyList<KpiValueDto> Kpis,
    IReadOnlyList<LiveVesselDto>? Vessels,
    LiveTrucksDto? Trucks,
    IReadOnlyList<ReportDto> Reports);

/// <summary>
/// Tàu đang ở cầu. Giờ là UTC như <see cref="VesselVisitDto"/>. <c>Total</c>, <c>Remaining</c>: null ở container (TOS không có số kế hoạch tàu).
/// <c>Status</c>: "ok" (≥ định mức), "slow" (thấp hơn), "none" (thiếu định mức hoặc năng suất).
/// (bổ sung 21/12) <c>DischargePlan</c>/<c>LoadPlan</c>: container = DIS_QTY/LOAD_QTY (&gt; 0, không thì null); RoRo = số dòng chi tiết
/// CargoClass 1 (nhập) / 3 (xuất). <c>Etc</c>: giờ dự kiến xong (ETC), UTC.
/// </summary>
public sealed record LiveVesselDto(
    string ShipKey, string? ShipId, string? Voyage, string? Operator, string? Berth, string? BerthDate, string? LastMove,
    int Discharged, int Loaded, int? Total, int? Remaining, double? Productivity, double? Norm, string Status,
    int? DischargePlan, int? LoadPlan, string? Etc);

/// <summary>Xe trong cảng quá chuẩn. <c>ShowPlate</c> false thì mọi <c>TruckNo</c> null (thiếu <c>opc.scope.plate</c>).</summary>
public sealed record LiveTrucksDto(double? ThresholdMinutes, int Total, bool ShowPlate, IReadOnlyList<LiveTruckDto> Rows);

/// <summary><c>TimeIn</c> UTC. <c>Minutes</c>: số phút đã ở trong cảng tính tới <c>asOf</c>.</summary>
public sealed record LiveTruckDto(
    string? TruckNo, string? Operation, string? CntrNo, string? Location, string? Equipment, string? TimeIn, int Minutes);

/// <summary>
/// <c>GET/PUT /api/targets</c> (contract v1.19 mục 20.5). <c>Plans</c>: mỗi khoá 12 số (tháng 1–12) hoặc null. <c>Norms</c>: mỗi khoá 1 số
/// hoặc null. Ở PUT, khoá không gửi thì giữ nguyên; null là xoá.
/// </summary>
public sealed record TargetsDto(
    int Year,
    IReadOnlyDictionary<string, IReadOnlyList<decimal?>> Plans,
    IReadOnlyDictionary<string, decimal?> Norms,
    string? UpdatedAt,
    string? UpdatedBy);

public sealed record TargetsRequest(
    int? Year,
    Dictionary<string, List<decimal?>?>? Plans,
    Dictionary<string, decimal?>? Norms);
