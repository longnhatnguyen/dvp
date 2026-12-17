namespace DvpDashboard.Api.Contracts;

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
