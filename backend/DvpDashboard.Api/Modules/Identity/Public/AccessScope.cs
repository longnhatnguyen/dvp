using System.Security.Claims;
using Codes = DvpDashboard.Api.Modules.Identity.Public.Permissions;

namespace DvpDashboard.Api.Modules.Identity.Public;

public enum WorkforceScope { None, Own, All }

/// <summary>
/// Quyền hiệu lực của 1 người xem, tính từ claims của phiên (hợp quyền của mọi vai trò, contract v1.9 mục 4.2).
/// Là đầu vào duy nhất cho việc lọc dữ liệu dashboard (mục 8).
/// </summary>
public sealed class AccessScope
{
    /// <summary>Thứ tự tab theo contract mục 4.2.</summary>
    public static readonly IReadOnlyList<string> TabOrder =
        ["overview", "throughput", "roro", "operations", "opc_now", "opc_period", "opr_now", "opr_period", "gate", "workforce", "finance"];

    private static readonly string[] ViewAndExport = [PermissionCatalog.View, PermissionCatalog.Export];
    private static readonly string[] ViewOnly = [PermissionCatalog.View];

    private readonly HashSet<string> _permissions;

    private AccessScope(IEnumerable<string> permissions, string? departmentCode)
    {
        _permissions = new HashSet<string>(permissions, StringComparer.Ordinal);
        DepartmentCode = string.IsNullOrWhiteSpace(departmentCode) ? null : departmentCode;

        // Phạm vi tính theo tài khoản, không theo từng vai trò. "own" cần cả quyền lẫn phòng ban: không có phòng thì không có gì để xem.
        Workforce = Has(Codes.HrScopeAll) ? WorkforceScope.All
            : Has(Codes.HrScopeOwn) && DepartmentCode is not null ? WorkforceScope.Own
            : WorkforceScope.None;

        // Màn xem được khi có ít nhất 1 mã .view của màn đó; màn Nhân sự cần thêm phạm vi.
        var dataTabs = PermissionCatalog.Screens
            .Where(s => s.Reports.Any(r => Has(r.ViewCode)) && (s.Tab != "workforce" || Workforce != WorkforceScope.None))
            .Select(s => s.Tab)
            .ToHashSet(StringComparer.Ordinal);
        // Tổng quan chỉ gồm chỉ tiêu Container/RoRo: chỉ mở khi có màn số liệu ngoài gate (gate tự chứa, không góp KPI vào Tổng quan).
        if (dataTabs.Any(t => t != "gate")) dataTabs.Add("overview");
        // v1.21 mục 22.2: gate.scan (bảo vệ ghi lượt) mở màn gate để vào form ghi, nhưng không phải màn số liệu nên không mở overview.
        if (Has(Codes.GateScan)) dataTabs.Add("gate");
        Tabs = TabOrder.Where(dataTabs.Contains).ToList();
        Modules = PermissionCatalog.Modules.Where(m => m.Screens.Any(s => dataTabs.Contains(s.Tab))).Select(m => m.Code).ToList();
        Permissions = PermissionCatalog.Ordered(_permissions);

        Admin = new[]
            {
                (Area: "users", Perm: Codes.AdminUsers),
                (Area: "roles", Perm: Codes.AdminRoles),
                (Area: "audit", Perm: Codes.AdminAudit),
                (Area: "settings", Perm: Codes.AdminSettings),
                (Area: "org", Perm: Codes.AdminOrg),
                (Area: "groups", Perm: Codes.AdminGroups),
            }
            .Where(a => Has(a.Perm)).Select(a => a.Area).ToList();
    }

    public string? DepartmentCode { get; }
    public WorkforceScope Workforce { get; }
    public IReadOnlyList<string> Tabs { get; }

    /// <summary>Module có ít nhất 1 màn xem được, thứ tự danh mục (container, roro, finance, hr). Không bao giờ có bulk.</summary>
    public IReadOnlyList<string> Modules { get; }

    /// <summary>Mã hiệu lực có trong danh mục, theo thứ tự danh mục. Mã lạ còn sót trong DB không lọt ra đây.</summary>
    public IReadOnlyList<string> Permissions { get; }

    public IReadOnlyList<string> Admin { get; }

    /// <summary>Giá trị <c>workforceScope</c> của MeDto: "all", "own" hoặc null.</summary>
    public string? WorkforceScopeName => Workforce switch
    {
        WorkforceScope.All => "all",
        WorkforceScope.Own => "own",
        _ => null,
    };

    public bool Has(string permission) => _permissions.Contains(permission);

    public bool CanView(string tab) => Tabs.Contains(tab);

    /// <summary>
    /// Báo cáo <paramref name="reportId"/> (kể cả <c>ov_*</c> ở Tổng quan) có trong response không: có mã view của nút nguồn.
    /// Báo cáo không có nút trong danh mục thì không ai xem được.
    /// </summary>
    public bool CanViewReport(string reportId) => PermissionCatalog.Report(reportId) is { } node && Has(node.ViewCode);

    /// <summary><c>ReportDto.actions</c> (contract v1.9 mục 8): luôn có "view", thêm "export" khi có mã export của nút nguồn.</summary>
    public IReadOnlyList<string> ReportActions(string reportId) =>
        PermissionCatalog.Report(reportId) is { ExportCode: { } export } && Has(export) ? ViewAndExport : ViewOnly;

    /// <summary>Có nút "Chỉ tiêu và cảnh báo" của màn <paramref name="tab"/>: mở KPI có màn gốc là màn này, ở mọi màn kể cả Tổng quan.</summary>
    public bool CanViewSummary(string tab) => PermissionCatalog.Screen(tab) is { } screen && screen.Summary is { } summary && Has(summary.ViewCode);

    public static AccessScope From(ClaimsPrincipal user) =>
        new(user.FindAll(AppClaims.Permission).Select(c => c.Value), user.FindFirst(AppClaims.Department)?.Value);

    public static AccessScope Of(IEnumerable<string> permissions, string? departmentCode) => new(permissions, departmentCode);
}
