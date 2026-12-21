
namespace DvpDashboard.Api.Modules.Identity.Contracts;

/// <summary>Body của POST/PUT <c>/api/me/filters</c> (contract v1.15 mục 17.1). Ngày dạng yyyy-MM-dd.</summary>
public sealed record SavedFilterRequest(
    string? Name, string? PeriodType, string? Compare, bool? Latest,
    int? Year, int? Index, string? Date, string? From, string? To);

/// <summary>Một bộ lọc đã lưu của tài khoản đang đăng nhập. Tham số không dùng cho kiểu kỳ (hoặc <c>latest = true</c>) là null.</summary>
public sealed record SavedFilterDto(
    int Id, string Name, string PeriodType, string Compare, bool Latest,
    int? Year, int? Index, string? Date, string? From, string? To, string CreatedAt);

/// <summary>Body của PUT <c>/api/me/favorites</c> (contract v1.15 mục 17.2).</summary>
public sealed record FavoritesRequest(IReadOnlyList<string?>? ReportIds);

/// <summary>Báo cáo yêu thích theo thứ tự người dùng xếp.</summary>
public sealed record FavoritesDto(IReadOnlyList<string> ReportIds);
