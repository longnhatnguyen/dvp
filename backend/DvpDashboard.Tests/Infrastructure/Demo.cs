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

    /// <summary>Tháng 11/2026: kỳ mặc định (tháng cuối có dữ liệu), có sự cố cẩu QC06 và khu A quá tải trong mock.</summary>
    public const string Nov2026 = "periodType=month&year=2026&index=11";

    public static readonly string[] Tabs = ["overview", "throughput", "operations", "workforce", "finance"];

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
        new(Bgd, null, ["Ban Giám đốc"], ["overview", "throughput", "operations", "workforce", "finance"], "all", [],
            ["teu", "vessel_calls", "gcr", "port_stay", "revenue", "profit", "payroll", "teu_per_worker"]),
        // "own": bỏ teu_per_worker (contract mục 8).
        new(KhaiThac, "KTCT", ["Khai thác", "Trưởng đơn vị"], ["overview", "throughput", "operations", "workforce"], "own", [],
            ["teu", "vessel_calls", "gcr", "port_stay", "payroll"]),
        new(KyThuat, "KTVT", ["Kỹ thuật – Cơ giới", "Trưởng đơn vị"], ["overview", "operations", "workforce"], "own", [],
            ["gcr", "port_stay", "payroll"]),
        new(TaiChinh, "TCKT", ["Tài chính – Kế toán", "Trưởng đơn vị"], ["overview", "workforce", "finance"], "own", [],
            ["revenue", "profit", "payroll"]),
        new(NhanSu, "HCNS", ["Nhân sự"], ["overview", "workforce"], "all", [],
            ["payroll", "teu_per_worker"]),
    ];

    public static Account Get(string userName) => Accounts.Single(a => a.UserName == userName);

    public static TheoryData<string> AccountNames()
    {
        var data = new TheoryData<string>();
        foreach (var a in Accounts) data.Add(a.UserName);
        return data;
    }
}
