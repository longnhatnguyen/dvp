namespace DvpDashboard.Tests.Infrastructure;

/// <summary>Kỳ vọng lấy thẳng từ contract (mục 3, 4, 9), không lấy từ code API.</summary>
public static class Demo
{
    public const string Admin = "admin";
    public const string Bgd = "bgd";
    public const string KhaiThac = "tp.khaithac";
    public const string KyThuat = "tp.kythuat";
    public const string TaiChinh = "tp.taichinh";
    public const string NhanSu = "nhansu";

    public const string SystemRole = "Quản trị hệ thống";

    /// <summary>Tháng 11/2026. Chưa đồng bộ TOS thì mọi số null; test cần số tự đồng bộ TOS giả (<see cref="TosSyncFactory"/>).</summary>
    public const string Nov2026 = "periodType=month&year=2026&index=11";

    public static readonly string[] Tabs =
        ["overview", "throughput", "roro", "operations", "opc_now", "opc_period", "opr_now", "opr_period", "gate", "workforce", "finance"];

    /// <summary>(v1.19) Màn chế độ Hiện tại: đọc qua <c>GET /api/live/{tab}</c>, không qua <c>/api/dashboard</c>.</summary>
    public static bool IsLive(string tab) => tab.EndsWith("_now", StringComparison.Ordinal);

    /// <summary>(v1.20) Màn "Đang phát triển": có trong <c>me.tabs</c> nhưng chưa có số liệu, <c>/api/dashboard/{tab}</c> trả 404.</summary>
    public static bool IsComingSoon(string tab) => tab == "gate";

    /// <summary>Màn đọc qua <c>/api/dashboard/{tab}</c> (có kỳ) và đã có số liệu.</summary>
    public static readonly string[] DashboardTabs = Tabs.Where(t => !IsLive(t) && !IsComingSoon(t)).ToArray();

    /// <summary>Màn đọc được số liệu (Hiện tại hoặc có kỳ).</summary>
    public static readonly string[] DataTabs = Tabs.Where(t => !IsComingSoon(t)).ToArray();

    /// <summary>URL đọc 1 màn: <c>/api/live/{tab}</c> cho màn Hiện tại, <c>/api/dashboard/{tab}?</c>tháng 11/2026 cho màn khác.</summary>
    public static string Url(string tab) => IsLive(tab) ? $"/api/live/{tab}" : $"/api/dashboard/{tab}?{Nov2026}";

    public static readonly IReadOnlyDictionary<string, string> Departments = new Dictionary<string, string>
    {
        ["KTCT"] = "Khai thác cầu tàu",
        ["KTB"] = "Khai thác bãi",
        ["CG"] = "Cơ giới",
        ["TVCT"] = "Thương vụ – Chứng từ",
        ["KTVT"] = "Kỹ thuật – Vật tư",
        ["ANC"] = "An ninh – Cổng",
        ["TCKT"] = "Tài chính – Kế toán",
        ["HCNS"] = "Hành chính – Nhân sự",
    };

    public sealed record Account(
        string UserName, string? DepartmentCode, string[] Roles, string[] Tabs, string? WorkforceScope, string[] Admin,
        string[] OverviewKpis, string[] Modules, string[] Permissions);

    public static readonly Account[] Accounts =
    [
        // v1.21 mục 22.2: vai trò hệ thống có gate.scan nên thấy màn gate (không có overview, không module số liệu nào khác).
        new(Admin, null, [SystemRole], ["gate"], null, ["users", "roles", "audit", "settings", "org", "groups"], [], ["gate"],
            Ordered([Rbac.GateScan, Rbac.DataSync, Rbac.DataTargets, .. Rbac.AdminCodes])),
        // Tổng quan v1.7 chỉ có Container và RoRo. Quyền của vai trò mẫu theo contract v1.9 mục 4.5.
        // v1.19 mục 20.2: vai trò có container.tp_summary.view nhận mọi mã opc.* và opc.scope.plate; có roro.rr_summary.view nhận opr.*. v1.20: có container.tp_summary.view nhận gate.*.
        new(Bgd, null, ["Ban Giám đốc"], ["overview", "throughput", "roro", "operations", "opc_now", "opc_period", "opr_now", "opr_period", "gate", "workforce", "finance"], "all", [],
            ["teu", "vessel_calls", "bph", "port_stay", "roro_units", "roro_tonnes"], ["container", "roro", "opc", "opr", "gate", "finance", "hr"],
            Ordered([.. Rbac.LeavesOf("container."), .. Rbac.LeavesOf("roro."), .. Rbac.LeavesOf("opc."), Rbac.OpcScopePlate, .. Rbac.LeavesOf("opr."), .. Rbac.LeavesOf("gate."),
                .. Rbac.LeavesOf("finance."), .. Rbac.LeavesOf("hr.wf_"), Rbac.ScopeAll])),
        new(KhaiThac, "KTCT", ["Khai thác", "Trưởng đơn vị"], ["overview", "throughput", "roro", "operations", "opc_now", "opc_period", "opr_now", "opr_period", "gate", "workforce"], "own", [],
            ["teu", "vessel_calls", "bph", "port_stay", "roro_units", "roro_tonnes"], ["container", "roro", "opc", "opr", "gate", "hr"],
            Ordered([.. Rbac.LeavesOf("container."), .. Rbac.LeavesOf("roro."), .. Rbac.LeavesOf("opc."), Rbac.OpcScopePlate, .. Rbac.LeavesOf("opr."), .. Rbac.LeavesOf("gate."),
                .. Rbac.LeavesOf("hr.wf_"), Rbac.ScopeOwn])),
        new(KyThuat, "KTVT", ["Kỹ thuật – Cơ giới", "Trưởng đơn vị"], ["overview", "operations", "workforce"], "own", [],
            ["bph", "port_stay"], ["container", "hr"],
            Ordered([.. Rbac.LeavesOf("container.op_"), .. Rbac.LeavesOf("hr.wf_"), Rbac.ScopeOwn])),
        new(TaiChinh, "TCKT", ["Tài chính – Kế toán", "Trưởng đơn vị"], ["overview", "workforce", "finance"], "own", [],
            [], ["finance", "hr"],
            Ordered([.. Rbac.LeavesOf("finance."), .. Rbac.LeavesOf("hr.wf_"), Rbac.ScopeOwn])),
        new(NhanSu, "HCNS", ["Nhân sự"], ["overview", "workforce"], "all", [],
            [], ["hr"],
            Ordered([.. Rbac.LeavesOf("hr.wf_"), Rbac.ScopeAll])),
    ];

    /// <summary>Theo thứ tự danh mục, như <c>me.permissions</c> (contract mục 5).</summary>
    private static string[] Ordered(string[] codes) => Rbac.All.Where(codes.Contains).ToArray();

    public static Account Get(string userName) => Accounts.Single(a => a.UserName == userName);

    public static TheoryData<string> AccountNames()
    {
        var data = new TheoryData<string>();
        foreach (var a in Accounts) data.Add(a.UserName);
        return data;
    }
}
