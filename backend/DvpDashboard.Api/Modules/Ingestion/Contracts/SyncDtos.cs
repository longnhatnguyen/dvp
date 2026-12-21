using DvpDashboard.Api.Modules.Shared;

namespace DvpDashboard.Api.Modules.Ingestion.Contracts;

/// <summary>Body của POST /api/sync/tos (contract mục 12.1). Ngày dạng yyyy-MM-dd, đều tuỳ chọn.</summary>
public sealed record SyncRequest(string? From, string? To);

/// <summary>Một lần đồng bộ. Status: running | succeeded | failed.</summary>
public sealed record SyncRunDto(
    long Id,
    string StartedAt,
    string? FinishedAt,
    string From,
    string To,
    string Status,
    string RequestedBy,
    int ContainerRows,
    int RoroRows,
    int VesselRows,
    int GateRows,
    int DwellRows,
    int RevenueRows,
    int StaffRows,
    string? Error);

/// <summary>Một trang lịch sử đồng bộ (contract v1.6 mục 12.1, 14), kèm giờ thành công gần nhất.</summary>
public sealed record SyncStatusDto(string? LastSuccessAt, IReadOnlyList<SyncRunDto> Items, int Total, int Page, int PageSize)
    : IPage<SyncRunDto>;

/// <summary>Body của PUT /api/sync/vessels/{shipKey}/period. Period null = bỏ sửa tay.</summary>
public sealed record VesselPeriodRequest(string? Period, string? Reason);

/// <summary>Một chuyến tàu và kỳ ghi nhận (contract mục 12.3). Giờ là UTC; kỳ dạng yyyy-MM.</summary>
public sealed record VesselVisitDto(
    string ShipKey,
    string? ShipId,
    string? Voyage,
    string? Operator,
    string? Berth,
    string? Ata,
    string? BerthDate,
    string? Atd,
    string? LastWorkAt,
    string DefaultPeriod,
    string Period,
    bool IsManual,
    string? ManualReason,
    string? ManualBy,
    string? ManualAt,
    int? Teu,
    int? Boxes,
    int? RoroUnits,
    double? RoroTonnes);

/// <summary>
/// Body của PUT /api/sync/schedule (contract v1.11 mục 12.5). Nullable để thiếu trường trả 400 thay vì nhận mặc định.
/// Riêng <paramref name="LookbackDays"/> (v1.13): null là "từ đầu tháng trước".
/// </summary>
public sealed record SyncScheduleRequest(bool? Enabled, int? IntervalHours, int? LookbackDays = null);

/// <summary>Lịch đồng bộ tự động (contract v1.11 mục 12.5). Giờ là UTC.</summary>
public sealed record SyncScheduleDto(bool Enabled, int IntervalHours, int? LookbackDays, string? NextRunAt, string? LastRunAt, string? UpdatedBy, string? UpdatedAt);
