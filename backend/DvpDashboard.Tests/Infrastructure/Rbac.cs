namespace DvpDashboard.Tests.Infrastructure;

/// <summary>
/// Danh mục quyền v1.9 chép từ contract mục 4.1 (không lấy từ code API), cùng các bước dựng tài khoản có đúng một tập quyền.
/// </summary>
public static class Rbac
{
    /// <summary>Nút báo cáo theo thứ tự contract: (mã gốc, màn, có export).</summary>
    public static readonly (string Code, string Tab, bool Export)[] Reports =
    [
        ("container.tp_summary", "throughput", false),
        ("container.tp_monthly", "throughput", true),
        ("container.tp_mix", "throughput", true),
        ("container.tp_lines", "throughput", true),
        ("container.tp_calendar", "throughput", true),
        ("container.tp_calls", "throughput", true),
        ("container.op_summary", "operations", false),
        ("container.op_productivity", "operations", true),
        ("container.op_vessel_time", "operations", true),
        ("container.op_occupancy", "operations", true),
        ("container.op_dwell", "operations", true),
        ("container.op_truck", "operations", true),
        ("roro.rr_summary", "roro", false),
        ("roro.rr_units", "roro", true),
        ("roro.rr_tonnes", "roro", true),
        ("roro.rr_calls", "roro", true),
        ("roro.rr_mix", "roro", true),
        ("roro.rr_operators", "roro", true),
        ("finance.fn_summary", "finance", false),
        ("finance.fn_revenue", "finance", true),
        ("finance.fn_unit", "finance", true),
        ("hr.wf_summary", "workforce", false),
        ("hr.wf_productivity", "workforce", true),
        ("hr.wf_headcount", "workforce", true),
    ];

    public const string ScopeAll = "hr.scope.all";
    public const string ScopeOwn = "hr.scope.own";
    public const string DataSync = "data.sync";
    /// <summary>(v1.16 mục 18.6) 6 mã quản trị, 3 mã cuối mới.</summary>
    public static readonly string[] AdminCodes = ["admin:users", "admin:roles", "admin:audit", "admin:settings", "admin:org", "admin:groups"];

    /// <summary>52 mã theo thứ tự danh mục (contract mục 4.1, 6; v1.16 mục 18.6).</summary>
    public static readonly string[] All =
    [
        .. Reports.SelectMany(Leaves),
        ScopeAll, ScopeOwn, DataSync, .. AdminCodes,
    ];

    /// <summary>Mọi mã view và export của các nút có mã gốc bắt đầu bằng <paramref name="prefix"/>.</summary>
    public static string[] LeavesOf(string prefix) =>
        Reports.Where(r => r.Code.StartsWith(prefix, StringComparison.Ordinal)).SelectMany(Leaves).ToArray();

    private static IEnumerable<string> Leaves((string Code, string Tab, bool Export) r) =>
        r.Export ? [r.Code + ".view", r.Code + ".export"] : [r.Code + ".view"];

    /// <summary>Id báo cáo (cả Tổng quan) và mã KPI có thể xuất hiện trong response, để kiểm "không lộ" trên toàn bộ JSON.</summary>
    public static readonly string[] ReportIds =
    [
        "ov_teu", "ov_roro_units",
        "tp_monthly", "tp_mix", "tp_lines", "tp_calendar", "tp_calls",
        "op_productivity", "op_vessel_time", "op_occupancy", "op_dwell", "op_truck",
        "rr_units", "rr_tonnes", "rr_calls", "rr_mix", "rr_operators",
        "fn_revenue", "fn_unit", "wf_productivity", "wf_headcount",
    ];

    public static readonly string[] KpiCodes =
    [
        "teu", "vessel_calls", "boxes", "teu_per_call", "empty_ratio",
        "bph", "port_stay", "berth_occupancy", "dwell_time", "truck_turnaround",
        "roro_units", "roro_tonnes", "roro_calls", "roro_units_per_call",
        "revenue", "revenue_per_teu", "headcount", "teu_per_worker",
    ];

    /// <summary>Tạo vai trò đúng các quyền đã cho, tạo tài khoản giữ vai trò đó rồi đổi mật khẩu tạm; trả phiên của tài khoản.</summary>
    public static async Task<ApiSession> UserWithAsync(DvpApiFactory factory, string userName, string? departmentCode, params string[] permissions)
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var role = $"Vai trò {userName}";
        await admin.CreateRoleAsync(role, permissions);
        var (_, temporary, _) = await admin.CreateUserAsync(userName, departmentCode, role);
        return (await AdminApi.ActivateAsync(factory, userName, temporary)).Session;
    }
}
