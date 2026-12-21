using DvpDashboard.Api.Modules.Reporting.Public;

namespace DvpDashboard.Tests.Infrastructure;

/// <summary>
/// Bản sao chạy được của luật quyền v1.8 (trước phân quyền 3 cấp), chỉ dùng làm kỳ vọng cho test tương đương của migration
/// <c>Rbac3Level</c> (contract v1.9 mục 16 #1). Chép từ <c>Auth/AccessScope.cs</c>, <c>DashboardService.IsKpiVisible</c> và điều kiện lọc
/// trong <c>TabReports</c> ở commit 758cc89. Không sửa theo code mới: lệch nhau chính là điều test cần bắt.
/// </summary>
public sealed class LegacyAccessV18
{
    public const string Throughput = "tab:throughput";
    public const string Operations = "tab:operations";
    public const string Finance = "tab:finance";
    public const string WorkforceAll = "tab:workforce:all";
    public const string WorkforceOwn = "tab:workforce:own";
    public const string DataSync = "data:sync";

    /// <summary>6 mã số liệu cũ: mọi tập con của chúng là mọi vai trò số liệu có thể có ở v1.8.</summary>
    public static readonly string[] DataCodes = [Throughput, Operations, Finance, WorkforceAll, WorkforceOwn, DataSync];

    private static readonly string[] TabOrder = ["overview", "throughput", "roro", "operations", "workforce", "finance"];

    private readonly HashSet<string> _permissions;

    public LegacyAccessV18(IEnumerable<string> permissions, string? departmentCode)
    {
        _permissions = new HashSet<string>(permissions, StringComparer.Ordinal);
        var department = string.IsNullOrWhiteSpace(departmentCode) ? null : departmentCode;

        WorkforceScope = Has(WorkforceAll) ? "all"
            : Has(WorkforceOwn) && department is not null ? "own"
            : null;

        var dataTabs = new HashSet<string>(StringComparer.Ordinal);
        if (Has(Throughput)) dataTabs.Add("throughput");
        if (Has(Throughput)) dataTabs.Add("roro");
        if (Has(Operations)) dataTabs.Add("operations");
        if (WorkforceScope is not null) dataTabs.Add("workforce");
        if (Has(Finance)) dataTabs.Add("finance");
        if (dataTabs.Count > 0) dataTabs.Add("overview");
        Tabs = TabOrder.Where(dataTabs.Contains).ToList();

        Admin = new[] { ("users", "admin:users"), ("roles", "admin:roles"), ("audit", "admin:audit") }
            .Where(a => Has(a.Item2)).Select(a => a.Item1).ToList();
    }

    public string? WorkforceScope { get; }
    public IReadOnlyList<string> Tabs { get; }
    public IReadOnlyList<string> Admin { get; }
    public bool CanSyncData => Has(DataSync);

    public bool Has(string permission) => _permissions.Contains(permission);

    public bool CanView(string tab) => Tabs.Contains(tab);

    /// <summary>v1.8 <c>IsKpiVisible</c>: xem được màn gốc; KPI nhân sự chỉ khi phạm vi mọi phòng. Màn gốc lấy từ <c>KpiValueDto.Tab</c>.</summary>
    public bool KpiVisible(string homeTab) => CanView(homeTab) && !(homeTab == "workforce" && WorkforceScope != "all");

    /// <summary>
    /// Áp luật v1.8 lên response của người toàn quyền cùng màn, cùng kỳ: KPI, báo cáo và cảnh báo người này lẽ ra thấy.
    /// Báo cáo v1.8: Tổng quan theo quyền xem màn nguồn; Nhân sự chỉ khi phạm vi mọi phòng; màn khác đủ cả.
    /// </summary>
    public (List<string> Kpis, List<string> Reports, List<string> Alerts) Filter(DashboardDto full) =>
    (
        full.Kpis.Where(k => KpiVisible(k.Tab)).Select(k => k.Code).ToList(),
        full.Reports.Select(r => r.Id).Where(id => full.Tab switch
        {
            "overview" => id == "ov_teu" ? CanView("throughput") : id == "ov_roro_units" ? CanView("roro") : true,
            "workforce" => WorkforceScope == "all",
            _ => true,
        }).ToList(),
        full.Alerts.Where(a => KpiVisible(a.Tab)).Select(a => a.KpiCode!).ToList()
    );
}
