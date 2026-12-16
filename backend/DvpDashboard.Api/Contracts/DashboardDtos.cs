namespace DvpDashboard.Api.Contracts;

public sealed record PeriodDto(string Type, int Year, int Index, string Label, string Start, string End, bool Partial);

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
    string Status,
    IReadOnlyList<double?> Sparkline,
    IReadOnlyList<string> SparklineLabels,
    string Formula,
    string Tab);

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
    string? Note = null);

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

public sealed record AlertDto(string Severity, string Title, string Detail, string Tab);

public sealed record DashboardDto(
    string Tab,
    PeriodDto Period,
    string Compare,
    string CompareLabel,
    string DataAsOf,
    bool Simulated,
    IReadOnlyList<KpiValueDto> Kpis,
    IReadOnlyList<ReportDto> Reports,
    IReadOnlyList<AlertDto> Alerts);

public sealed record MetaDto(string DataStart, string DataEnd, PeriodDto DefaultPeriod, bool Simulated);
