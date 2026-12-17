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

    public static readonly string[] Tabs = ["overview", "throughput", "roro", "operations", "workforce", "finance"];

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
        string[] OverviewKpis);

    public static readonly Account[] Accounts =
    [
        new(Admin, null, [SystemRole], [], null, ["users", "roles", "audit"], []),
        // Tổng quan v1.7 chỉ có Container và RoRo; RoRo tạm đi theo quyền Sản lượng (contract mục 4, 8).
        new(Bgd, null, ["Ban Giám đốc"], ["overview", "throughput", "roro", "operations", "workforce", "finance"], "all", [],
            ["teu", "vessel_calls", "bph", "port_stay", "roro_units", "roro_tonnes"]),
        new(KhaiThac, "KTCT", ["Khai thác", "Trưởng đơn vị"], ["overview", "throughput", "roro", "operations", "workforce"], "own", [],
            ["teu", "vessel_calls", "bph", "port_stay", "roro_units", "roro_tonnes"]),
        new(KyThuat, "KTVT", ["Kỹ thuật – Cơ giới", "Trưởng đơn vị"], ["overview", "operations", "workforce"], "own", [],
            ["bph", "port_stay"]),
        new(TaiChinh, "TCKT", ["Tài chính – Kế toán", "Trưởng đơn vị"], ["overview", "workforce", "finance"], "own", [],
            []),
        new(NhanSu, "HCNS", ["Nhân sự"], ["overview", "workforce"], "all", [],
            []),
    ];

    public static Account Get(string userName) => Accounts.Single(a => a.UserName == userName);

    public static TheoryData<string> AccountNames()
    {
        var data = new TheoryData<string>();
        foreach (var a in Accounts) data.Add(a.UserName);
        return data;
    }
}
