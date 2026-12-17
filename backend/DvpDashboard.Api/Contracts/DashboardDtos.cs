namespace DvpDashboard.Api.Contracts;

public sealed record PeriodDto(string Type, int Year, int Index, string Label, string Start, string End, bool Partial);

/// <summary>
/// <c>Source</c>: "tos" | "mock", nguồn của value/previous/sparkline. <c>TargetSource</c>: "mock" (kế hoạch) | "fixed" (chỉ tiêu cố định) | null
/// (contract mục 8, nguồn số).
/// </summary>
public sealed record KpiValueDto(
    string Code,
    string Name,
    string Unit,
    string Format,
    int Decimals,
    string Direction,
    double? Value,
    double? Target,
    string TargetLabel,
    double? Previous,
    string? Status,
    IReadOnlyList<double?> Sparkline,
    IReadOnlyList<string> SparklineLabels,
    string Formula,
    string Tab,
    string Source,
    string? TargetSource);

/// <summary>
/// Kind: bar-vs-line | line | stacked-bar | hbar | segments | calendar | waterfall.
/// Series role: actual | compare | part | table (chỉ hiện ở bảng).
/// </summary>
public sealed record ReportDto(
    string Id,
    string Title,
    string? Subtitle,
    string Kind,
    string Unit,
    string Format,
    int Decimals,
    IReadOnlyList<string> Categories,
    IReadOnlyList<SeriesDto> Series,
    IReadOnlyList<int>? Highlight = null,
    IReadOnlyList<ThresholdDto>? Thresholds = null,
    IReadOnlyList<SegmentGroupDto>? Groups = null,
    IReadOnlyList<CalendarPointDto>? Calendar = null,
    string? KpiCode = null,
    string? Note = null,
    string? Source = null);

public sealed record SeriesDto(
    string Name,
    string Role,
    IReadOnlyList<double?> Data,
    string? Unit = null,
    string? Format = null,
    int? Decimals = null);

public sealed record ThresholdDto(string Label, double Value, string Severity);

public sealed record SegmentGroupDto(string Label, string Unit, IReadOnlyList<SegmentPartDto> Parts);

public sealed record SegmentPartDto(string Name, double Value);

public sealed record CalendarPointDto(string Date, double Value);

/// <summary>
/// Một mục "Cần chú ý". Từ contract v1.1 có thêm các trường số ở cuối (đều có thể null):
/// cảnh báo KPI có <paramref name="KpiCode"/>, cảnh báo báo cáo (khu bãi, cẩu) có <paramref name="ReportId"/>.
/// ReferenceKind: "plan" (so với kế hoạch) | "threshold" (chỉ tiêu cố định hoặc ngưỡng). Source (v1.5): "tos" | "mock", nguồn của Value.
/// </summary>
public sealed record AlertDto(
    string Severity,
    string Title,
    string Detail,
    string Tab,
    string? KpiCode = null,
    string? ReportId = null,
    double? Value = null,
    double? Reference = null,
    string? ReferenceKind = null,
    string? Unit = null,
    string? Format = null,
    int? Decimals = null,
    string Source = "mock");

/// <summary>Phòng mà số nhân sự và lương trong response được giới hạn vào (chỉ khi quyền là "own").</summary>
public sealed record ScopeDto(string DepartmentCode, string DepartmentName);

public sealed record DashboardDto(
    string Tab,
    PeriodDto Period,
    string Compare,
    string CompareLabel,
    string DataAsOf,
    bool Simulated,
    IReadOnlyList<KpiValueDto> Kpis,
    IReadOnlyList<ReportDto> Reports,
    IReadOnlyList<AlertDto> Alerts,
    ScopeDto? Scope,
    string? LastSyncAt);

/// <summary><c>LastSyncAt</c>: giờ UTC lần đồng bộ TOS thành công gần nhất (contract v1.4), null nếu chưa có.</summary>
public sealed record MetaDto(string DataStart, string DataEnd, PeriodDto DefaultPeriod, bool Simulated, string? LastSyncAt);
