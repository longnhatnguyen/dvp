using System.Security.Claims;

namespace DvpDashboard.Api.Auth;

public enum WorkforceScope { None, Own, All }

/// <summary>
/// Quyền hiệu lực của 1 người xem, tính từ claims của phiên (hợp quyền của mọi vai trò, contract mục 4).
/// Là đầu vào duy nhất cho việc lọc dữ liệu dashboard.
/// </summary>
public sealed class AccessScope
{
    /// <summary>Thứ tự tab theo contract mục 4.</summary>
    public static readonly IReadOnlyList<string> TabOrder = ["overview", "throughput", "roro", "operations", "workforce", "finance"];

    private readonly HashSet<string> _permissions;

    private AccessScope(IEnumerable<string> permissions, string? departmentCode)
    {
        _permissions = new HashSet<string>(permissions, StringComparer.Ordinal);
        DepartmentCode = string.IsNullOrWhiteSpace(departmentCode) ? null : departmentCode;

        // "own" cần cả quyền lẫn phòng ban: không có phòng thì không có gì để xem.
        Workforce = Has(Permissions.WorkforceAll) ? WorkforceScope.All
            : Has(Permissions.WorkforceOwn) && DepartmentCode is not null ? WorkforceScope.Own
            : WorkforceScope.None;

        var dataTabs = new HashSet<string>(StringComparer.Ordinal);
        if (Has(Permissions.Throughput)) dataTabs.Add("throughput");
        // RoRo tạm đi theo quyền Sản lượng (contract v1.7 mục 4) tới khi phase 3 có quyền theo module.
        if (Has(Permissions.Throughput)) dataTabs.Add("roro");
        if (Has(Permissions.Operations)) dataTabs.Add("operations");
        if (Workforce != WorkforceScope.None) dataTabs.Add("workforce");
        if (Has(Permissions.Finance)) dataTabs.Add("finance");
        if (dataTabs.Count > 0) dataTabs.Add("overview");
        Tabs = TabOrder.Where(dataTabs.Contains).ToList();

        Admin = new[] { (Area: "users", Perm: Permissions.AdminUsers), (Area: "roles", Perm: Permissions.AdminRoles), (Area: "audit", Perm: Permissions.AdminAudit) }
            .Where(a => Has(a.Perm)).Select(a => a.Area).ToList();
    }

    public string? DepartmentCode { get; }
    public WorkforceScope Workforce { get; }
    public IReadOnlyList<string> Tabs { get; }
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

    public static AccessScope From(ClaimsPrincipal user) =>
        new(user.FindAll(AppClaims.Permission).Select(c => c.Value), user.FindFirst(AppClaims.Department)?.Value);

    public static AccessScope Of(IEnumerable<string> permissions, string? departmentCode) => new(permissions, departmentCode);
}
