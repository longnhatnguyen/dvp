namespace DvpDashboard.Api.Auth;

/// <summary>Tên các claim riêng của ứng dụng, đặt trong cookie phiên.</summary>
public static class AppClaims
{
    /// <summary>Quyền, lưu dưới dạng role claim (contract mục 4).</summary>
    public const string Permission = "perm";
    public const string FullName = "full_name";
    public const string Department = "department";
    public const string MustChangePassword = "must_change_password";
}

/// <summary>Danh mục quyền (contract mục 4).</summary>
public static class Permissions
{
    public const string Throughput = "tab:throughput";
    public const string Operations = "tab:operations";
    public const string Finance = "tab:finance";
    public const string WorkforceAll = "tab:workforce:all";
    public const string WorkforceOwn = "tab:workforce:own";
    public const string AdminUsers = "admin:users";
    public const string AdminRoles = "admin:roles";
    public const string AdminAudit = "admin:audit";
    /// <summary>Đồng bộ TOS và sửa kỳ ghi nhận chuyến tàu (contract v1.4). Không phải quyền admin:*, không mở tab nào.</summary>
    public const string DataSync = "data:sync";

    public sealed record Definition(string Code, string Group, string Name);

    public static readonly IReadOnlyList<Definition> All =
    [
        new(Throughput, "Màn hình", "Sản lượng"),
        new(Operations, "Màn hình", "Hiệu suất khai thác"),
        new(Finance, "Màn hình", "Tài chính"),
        new(WorkforceAll, "Nhân sự & Lương", "Tất cả phòng ban"),
        new(WorkforceOwn, "Nhân sự & Lương", "Chỉ phòng mình"),
        new(AdminUsers, "Quản trị", "Quản lý tài khoản"),
        new(AdminRoles, "Quản trị", "Quản lý vai trò"),
        new(AdminAudit, "Quản trị", "Xem nhật ký"),
        new(DataSync, "Dữ liệu", "Đồng bộ TOS, sửa kỳ ghi nhận"),
    ];

    public static bool Exists(string code) => All.Any(p => p.Code == code);
}
