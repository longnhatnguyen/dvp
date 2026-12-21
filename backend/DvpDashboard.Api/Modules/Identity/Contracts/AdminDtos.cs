
namespace DvpDashboard.Api.Modules.Identity.Contracts;

// Quản trị bổ sung (contract v1.16 mục 18).

/// <summary>Cài đặt bảo mật (18.1). <c>UpdatedAt</c>, <c>UpdatedBy</c> là null khi chưa ai lưu (đang dùng mặc định).</summary>
public sealed record SecuritySettingsDto(
    int SessionMinutes, bool SlidingSession, int LockoutAttempts, int LockoutMinutes,
    string? UpdatedAt, string? UpdatedBy, string ConcurrencyStamp);

/// <summary>Body PUT <c>/api/admin/settings</c>. Mọi trường bắt buộc; thiếu hoặc ngoài miền thì 400 đúng trường.</summary>
public sealed record SecuritySettingsRequest(
    int? SessionMinutes, bool? SlidingSession, int? LockoutAttempts, int? LockoutMinutes, string? ConcurrencyStamp);

/// <summary>Một lần đăng nhập/đăng xuất (18.2). <c>Result</c>: success | failure | locked | logout.</summary>
public sealed record LoginHistoryDto(string At, string UserName, string Result, string? Ip, string? UserAgent, string Detail);

/// <summary>Phòng ban hoặc chức vụ trong danh mục quản trị (18.3, 18.4). <c>UserCount</c> gồm cả tài khoản bị khoá.</summary>
public sealed record CatalogItemDto(string Code, string Name, bool Active, int UserCount);

public sealed record CatalogCreateRequest(string? Code, string? Name);

public sealed record CatalogUpdateRequest(string? Name, bool? Active);

/// <summary>Nhóm người dùng (18.5).</summary>
public sealed record GroupDto(
    string Id, string Name, string Description, IReadOnlyList<RoleRefDto> Roles, IReadOnlyList<GroupMemberDto> Members, string ConcurrencyStamp);

/// <summary><c>Status</c> như <see cref="UserSummaryDto"/>: active | disabled | locked.</summary>
public sealed record GroupMemberDto(string Id, string UserName, string FullName, string Status);

/// <summary>ConcurrencyStamp chỉ dùng cho PUT (bắt buộc), POST bỏ qua.</summary>
public sealed record GroupRequest(
    string? Name, string? Description, IReadOnlyList<string?>? RoleIds, IReadOnlyList<string?>? UserIds, string? ConcurrencyStamp = null);
