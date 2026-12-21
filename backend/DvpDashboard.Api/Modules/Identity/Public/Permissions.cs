
namespace DvpDashboard.Api.Modules.Identity.Public;

/// <summary>Tên các claim riêng của ứng dụng, đặt trong cookie phiên.</summary>
public static class AppClaims
{
    /// <summary>Quyền, lưu dưới dạng role claim, mỗi claim 1 mã lá (contract mục 4).</summary>
    public const string Permission = "perm";
    public const string FullName = "full_name";
    public const string Department = "department";
    public const string MustChangePassword = "must_change_password";
}

/// <summary>
/// Mã quyền ngoài cây báo cáo (contract v1.9 mục 4.1). Mã báo cáo và thứ tự của mọi mã: <see cref="PermissionCatalog"/>.
/// </summary>
public static class Permissions
{
    /// <summary>
    /// Bất biến: chỉ 6 mã này (v1.16 thêm 3 mã cuối) bắt đầu bằng <see cref="AdminPrefix"/>. Luật chống leo thang (contract mục 6) và các truy vấn kiểm quyền
    /// quản trị trong <c>AdminProblems</c> dựa trên tiền tố, nên thêm mã khác mang tiền tố này là mở đường vòng quanh luật đó.
    /// </summary>
    public const string AdminPrefix = "admin:";
    public const string AdminUsers = "admin:users";
    public const string AdminRoles = "admin:roles";
    public const string AdminAudit = "admin:audit";
    public const string AdminSettings = "admin:settings";
    public const string AdminOrg = "admin:org";
    public const string AdminGroups = "admin:groups";

    /// <summary>Đồng bộ TOS và sửa kỳ ghi nhận chuyến tàu. Không phải quyền admin:*, không mở màn nào. Trước v1.9 là <c>data:sync</c>.</summary>
    public const string DataSync = "data.sync";

    /// <summary>(v1.19) Xem và sửa kế hoạch, định mức nhập tay (<c>/api/targets</c>). Không phải quyền admin:*, không mở màn nào.</summary>
    public const string DataTargets = "data.targets";

    /// <summary>
    /// (v1.19) Xem biển số xe (<c>TruckNo</c>, dữ liệu cá nhân) ở thẻ "Xe trong cảng quá chuẩn". Thiếu mã này thì <c>truckNo</c> luôn null.
    /// Không mở màn nào.
    /// </summary>
    public const string OpcScopePlate = "opc.scope.plate";

    /// <summary>
    /// (v1.21 mục 22) Ghi lượt người vào/ra cửa (<c>POST /api/gate/passes</c>, <c>GET /api/gate/passes/last</c>). Mở tab <c>gate</c> nhưng
    /// không mở <c>overview</c>, không cho xem lịch sử hay thống kê (cần <c>gate.gt_history.view</c>, <c>gate.gt_stats.view</c>).
    /// </summary>
    public const string GateScan = "gate.scan";

    /// <summary>Phạm vi Nhân sự mọi phòng. Khác <see cref="HrScopeOwn"/>: có cả hai thì tính là mọi phòng (validate không cho lưu cả hai).</summary>
    public const string HrScopeAll = "hr.scope.all";

    /// <summary>Phạm vi Nhân sự phòng mình: cần tài khoản có phòng ban, không thì như không có phạm vi.</summary>
    public const string HrScopeOwn = "hr.scope.own";
}
