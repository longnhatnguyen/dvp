using System.Globalization;

namespace DvpDashboard.Api.Contracts;

public sealed record DepartmentDto(string Code, string Name);

/// <summary>
/// Người đang đăng nhập (contract mục 5). <c>Department</c> là null khi không thuộc phòng nào.
/// <c>Permissions</c>, <c>Modules</c> (v1.9): mọi mã hiệu lực theo thứ tự danh mục; module có ít nhất 1 màn xem được.
/// <c>CanSyncData</c> giữ tới v2.0 cho giao diện cũ (= có <c>data.sync</c>).
/// (v1.16) <c>Roles</c>: mọi vai trò hiệu lực (gán thẳng và qua nhóm), không trùng; <c>Position</c>, <c>Groups</c> (tên nhóm).
/// </summary>
public sealed record MeDto(
    string UserName,
    string FullName,
    DepartmentDto? Department,
    IReadOnlyList<string> Roles,
    bool MustChangePassword,
    IReadOnlyList<string> Tabs,
    string? WorkforceScope,
    IReadOnlyList<string> Admin,
    bool CanSyncData,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<string> Modules,
    PositionRefDto? Position,
    IReadOnlyList<string> Groups);

/// <summary>Chức vụ gắn với tài khoản (contract v1.16 mục 18.4).</summary>
public sealed record PositionRefDto(string Code, string Name);

/// <summary>Nhóm của tài khoản, chỉ đọc ở form tài khoản (contract v1.16 mục 18.5).</summary>
public sealed record GroupRefDto(string Id, string Name);

public sealed record LoginRequest(string? UserName, string? Password);

public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);

public sealed record RoleRefDto(string Id, string Name);

/// <summary>Status: active | disabled (admin đã khoá) | locked (đang khoá tạm vì nhập sai). LastLoginAt là null nếu chưa đăng nhập lần nào.</summary>
public sealed record UserSummaryDto(
    string Id,
    string UserName,
    string FullName,
    DepartmentDto? Department,
    IReadOnlyList<RoleRefDto> Roles,
    string Status,
    bool MustChangePassword,
    string? LastLoginAt,
    string ConcurrencyStamp,
    PositionRefDto? Position,
    IReadOnlyList<GroupRefDto> Groups);

public sealed record CreateUserRequest(
    string? UserName, string? FullName, string? DepartmentCode, IReadOnlyList<string?>? RoleIds, string? PositionCode = null);

/// <summary>
/// <c>PositionCode</c> (v1.16) là <see cref="System.Text.Json.JsonElement"/> để phân biệt "không gửi" (Undefined: giữ nguyên chức vụ,
/// FE cũ không làm mất chức vụ) với <c>null</c> (bỏ chức vụ) và chuỗi (mã chức vụ).
/// </summary>
public sealed record UpdateUserRequest(
    string? FullName, string? DepartmentCode, IReadOnlyList<string?>? RoleIds, string? ConcurrencyStamp,
    System.Text.Json.JsonElement PositionCode = default);

public sealed record CreateUserResultDto(UserSummaryDto User, string TemporaryPassword);

public sealed record TemporaryPasswordDto(string TemporaryPassword);

public sealed record RoleDto(
    string Id, string Name, string Description, IReadOnlyList<string> Permissions, int UserCount, bool System, string ConcurrencyStamp,
    int GroupCount);

/// <summary>Cây quyền (contract v1.9 mục 6, <c>GET /api/admin/permissions</c>). Thứ tự mảng là thứ tự hiển thị.</summary>
public sealed record PermissionTreeDto(
    IReadOnlyList<PermissionActionDto> Actions, IReadOnlyList<PermissionModuleDto> Modules, IReadOnlyList<PermissionGroupDto> Groups);

/// <summary>Status: active | coming_soon (giao diện hiện mờ, không tick được, không có mã).</summary>
public sealed record PermissionActionDto(string Code, string Name, string Status);

/// <summary><c>Scope</c>: phạm vi Nhân sự, chỉ module hr có; module khác null.</summary>
public sealed record PermissionModuleDto(
    string Code, string Name, string Status, IReadOnlyList<PermissionScreenDto> Screens, IReadOnlyList<PermissionNameDto>? Scope);

public sealed record PermissionScreenDto(string Code, string Name, IReadOnlyList<PermissionReportDto> Reports);

public sealed record PermissionReportDto(string Code, string Name, IReadOnlyList<PermissionLeafDto> Permissions);

public sealed record PermissionLeafDto(string Code, string Action);

public sealed record PermissionNameDto(string Code, string Name);

public sealed record PermissionGroupDto(string Code, string Name, IReadOnlyList<PermissionNameDto> Permissions);

/// <summary>ConcurrencyStamp chỉ dùng cho PUT (bắt buộc), POST bỏ qua.</summary>
public sealed record RoleRequest(string? Name, string? Description, IReadOnlyList<string?>? Permissions, string? ConcurrencyStamp = null);

public sealed record AuditDto(string At, string UserName, string Action, string Detail, string? Ip, string? UserAgent);

/// <summary>Một trang nhật ký (contract v1.6 mục 7, 14).</summary>
public sealed record AuditPageDto(IReadOnlyList<AuditDto> Items, int Total, int Page, int PageSize) : IPage<AuditDto>;

public static class IsoTime
{
    /// <summary>Giờ UTC lưu trong DB (EF trả về Kind = Unspecified) → "2026-12-16T13:05:00Z".</summary>
    public static string Utc(DateTime value) =>
        DateTime.SpecifyKind(value, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    public static string? Utc(DateTime? value) => value is { } v ? Utc(v) : null;
}
