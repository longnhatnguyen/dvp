using System.Collections.Frozen;
using DvpDashboard.Api.Modules.Identity.Contracts;

namespace DvpDashboard.Api.Modules.Identity.Public;

/// <summary>
/// Danh mục quyền dạng cây cố định (contract v1.9 mục 4.1): module → màn → nút báo cáo → mã lá <c>&lt;module&gt;.&lt;báo cáo&gt;.&lt;thao tác&gt;</c>.
/// Một nguồn cho validate, thứ tự hiển thị, <c>GET /api/admin/permissions</c>, lọc dashboard và seed vai trò mẫu.
/// So khớp mã đúng từng ký tự (Ordinal): không trim, không bỏ hoa thường.
/// </summary>
/// <remarks>
/// Thêm báo cáo ở <c>TabReports</c> thì thêm nút ở đây, kèm migration cấp quyền (contract mục 4.4); thiếu nút thì không ai thấy báo cáo đó
/// (test "Catalog_matches_reports_and_kpis_the_code_builds" bắt). Migration <c>Rbac3Level</c> giữ bản chép riêng các mã của v1.9:
/// sửa danh mục ở đây không được làm đổi migration đã chạy.
/// </remarks>
public static class PermissionCatalog
{
    public const string View = "view";
    public const string Export = "export";

    /// <summary>Một nút báo cáo, hoặc nút "Chỉ tiêu và cảnh báo" (<c>*_summary</c>, chỉ có view) của một màn.</summary>
    /// <param name="IdOverride">(v1.19) Id riêng khi phần sau module trùng với module khác (xem <see cref="Ops"/>).</param>
    /// <param name="ReportIds">(v1.19) Id các thẻ trong response do nút này mở, khi khác <see cref="Id"/> (1 nút mở 2 thẻ).</param>
    public sealed record ReportNode(string Code, string Name, bool Exportable = true, string? IdOverride = null,
        IReadOnlyList<string>? ReportIds = null)
    {
        /// <summary>Phần sau module: id báo cáo trong DashboardDto (<c>tp_monthly</c>), hoặc <c>tp_summary</c> với nút summary.</summary>
        public string Id => IdOverride ?? Code[(Code.IndexOf('.') + 1)..];
        public string ViewCode => $"{Code}.{View}";
        public string? ExportCode => Exportable ? $"{Code}.{Export}" : null;
        public IEnumerable<string> Leaves => ExportCode is { } export ? [ViewCode, export] : [ViewCode];
        public bool IsSummary => Id.EndsWith("_summary", StringComparison.Ordinal);
    }

    /// <summary><paramref name="Tab"/>: mã màn ở <c>/api/dashboard/{tab}</c>. Màn chỉ để gom nhóm, mã quyền không chứa màn.</summary>
    public sealed record ScreenNode(string Tab, string Name, IReadOnlyList<ReportNode> Reports)
    {
        /// <summary>Nút "Chỉ tiêu và cảnh báo"; null với màn không có KPI (v1.21: <c>gate</c>).</summary>
        public ReportNode? Summary => Reports.SingleOrDefault(r => r.IsSummary);
    }

    public sealed record NamedCode(string Code, string Name);

    /// <summary>Module "Đang phát triển" (<paramref name="ComingSoon"/>) không có màn, không có mã.</summary>
    public sealed record ModuleNode(string Code, string Name, IReadOnlyList<ScreenNode> Screens, IReadOnlyList<NamedCode>? Scope = null)
    {
        public bool ComingSoon => Screens.Count == 0;
        public IEnumerable<string> Leaves => Screens.SelectMany(s => s.Reports).SelectMany(r => r.Leaves).Concat((Scope ?? []).Select(s => s.Code));
    }

    public sealed record GroupNode(string Code, string Name, IReadOnlyList<NamedCode> Permissions);

    public static readonly IReadOnlyList<ModuleNode> Modules =
    [
        new("container", "Container",
        [
            new("throughput", "Sản lượng",
            [
                new("container.tp_summary", "Chỉ tiêu và cảnh báo", Exportable: false),
                new("container.tp_monthly", "Sản lượng thông qua"),
                new("container.tp_mix", "Cơ cấu sản lượng"),
                new("container.tp_lines", "Sản lượng theo hãng khai thác"),
                new("container.tp_calendar", "Sản lượng theo ngày"),
                new("container.tp_calls", "Lượt tàu"),
            ]),
            new("operations", "Hiệu suất khai thác",
            [
                new("container.op_summary", "Chỉ tiêu và cảnh báo", Exportable: false),
                new("container.op_productivity", "Năng suất giải phóng tàu"),
                new("container.op_vessel_time", "Thời gian bình quân 1 lượt tàu ở cảng"),
                new("container.op_occupancy", "Chiếm dụng cầu bến"),
                new("container.op_dwell", "Thời gian lưu bãi"),
                new("container.op_truck", "Thời gian xe qua cảng"),
            ]),
        ]),
        new("roro", "RoRo",
        [
            new("roro", "RoRo",
            [
                new("roro.rr_summary", "Chỉ tiêu", Exportable: false),
                new("roro.rr_units", "Số xe RoRo"),
                new("roro.rr_tonnes", "Khối lượng RoRo"),
                new("roro.rr_calls", "Lượt tàu RoRo"),
                new("roro.rr_mix", "Cơ cấu RoRo theo chiều"),
                new("roro.rr_operators", "RoRo theo hãng khai thác"),
            ]),
        ]),
        // v1.19 mục 20.2: Điều hành Container, Điều hành Ô tô (bố cục ĐHKT).
        new("opc", "Điều hành Container",
        [
            new("opc_now", "Hiện tại",
            [
                Ops("opc.now_summary", "Chỉ tiêu hiện tại", exportable: false),
                Ops("opc.now_vessels", "Tàu đang khai thác tại cầu"),
                Ops("opc.now_compare", "So sánh hiện tại và bình quân", reportIds: ["opc_now_compare_bph", "opc_now_compare_gate"]),
                Ops("opc.now_trucks", "Xe trong cảng quá chuẩn"),
                Ops("opc.now_occupancy", "Tỷ lệ lấp đầy bãi"),
                Ops("opc.now_stock_type", "Tồn bãi theo loại hàng"),
                Ops("opc.now_stock_line", "Tồn bãi theo hãng tàu"),
            ]),
            new("opc_period", "Định kỳ",
            [
                Ops("opc.pd_summary", "Chỉ tiêu kỳ", exportable: false),
                Ops("opc.pd_plan", "Sản lượng thực tế và kế hoạch"),
                Ops("opc.pd_lines", "Tỷ lệ sản lượng theo hãng"),
                Ops("opc.pd_productivity", "Năng suất nhập, xuất, bình quân"),
                Ops("opc.pd_cy", "Tỷ lệ CY / Shipside"),
            ]),
        ],
        Scope: [new(Permissions.OpcScopePlate, "Xem biển số xe")]),
        new("opr", "Điều hành Ô tô",
        [
            new("opr_now", "Hiện tại",
            [
                Ops("opr.now_summary", "Chỉ tiêu hiện tại", exportable: false),
                Ops("opr.now_vessels", "Tàu đang làm hàng"),
                Ops("opr.now_occupancy", "Tỷ lệ lấp đầy bãi ô tô"),
                Ops("opr.now_stock_maker", "Tồn bãi theo hãng xe"),
                Ops("opr.now_compare", "Năng suất hiện tại và bình quân"),
            ]),
            new("opr_period", "Định kỳ",
            [
                Ops("opr.pd_summary", "Chỉ tiêu kỳ", exportable: false),
                Ops("opr.pd_plan", "Sản lượng thực tế và kế hoạch"),
                Ops("opr.pd_makers", "Sản lượng và tỷ trọng theo hãng xe"),
            ]),
        ]),
        // v1.21 mục 22: lượt người vào/ra cửa (CCCD), số liệu qua /api/gate/*, không qua /api/dashboard (gate ở đó vẫn 404).
        // Màn không có nút *_summary (không có KPI). gate.scan là mã thao tác, mở tab gate nhưng không mở overview (AccessScope).
        new("gate", "Quản lý vào ra",
        [
            new("gate", "Quản lý vào ra",
            [
                new("gate.gt_history", "Lịch sử vào ra"),
                new("gate.gt_stats", "Thống kê vào ra"),
            ]),
        ],
        Scope: [new(Permissions.GateScan, "Ghi lượt vào ra")]),
        // Chưa có báo cáo hàng rời: mã không mở gì là mã vô nghĩa admin vẫn tick được (contract mục 4.1).
        new("bulk", "Hàng rời", []),
        new("finance", "Tài chính",
        [
            new("finance", "Tài chính",
            [
                new("finance.fn_summary", "Chỉ tiêu", Exportable: false),
                new("finance.fn_revenue", "Doanh thu"),
                new("finance.fn_unit", "Doanh thu trên mỗi TEU"),
            ]),
        ]),
        new("hr", "Nhân sự",
        [
            new("workforce", "Nhân sự",
            [
                new("hr.wf_summary", "Chỉ tiêu", Exportable: false),
                new("hr.wf_productivity", "Năng suất lao động"),
                new("hr.wf_headcount", "Lao động khối khai thác"),
            ]),
        ],
        Scope: [new(Permissions.HrScopeAll, "Tất cả phòng ban"), new(Permissions.HrScopeOwn, "Chỉ phòng mình")]),
    ];

    public static readonly IReadOnlyList<GroupNode> Groups =
    [
        new("data", "Dữ liệu",
        [
            new(Permissions.DataSync, "Đồng bộ TOS, sửa kỳ ghi nhận"),
            new(Permissions.DataTargets, "Kế hoạch và định mức"),
        ]),
        new("admin", "Quản trị",
        [
            new(Permissions.AdminUsers, "Quản lý tài khoản"),
            new(Permissions.AdminRoles, "Quản lý vai trò"),
            new(Permissions.AdminAudit, "Xem nhật ký"),
            new(Permissions.AdminSettings, "Cài đặt bảo mật"),
            new(Permissions.AdminOrg, "Phòng ban và chức vụ"),
            new(Permissions.AdminGroups, "Nhóm người dùng"),
        ]),
    ];

    /// <summary>
    /// Báo cáo ở Tổng quan không có mã riêng: theo nút của báo cáo nguồn ở màn gốc (cùng biểu đồ, cùng số, contract mục 4.1).
    /// </summary>
    private static readonly FrozenDictionary<string, string> OverviewSources = new Dictionary<string, string>
    {
        ["ov_teu"] = "container.tp_monthly",
        ["ov_roro_units"] = "roro.rr_units",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Mọi mã lá theo thứ tự danh mục: thứ tự của <c>me.permissions</c>, <c>RoleDto.permissions</c> và cây quyền.</summary>
    public static readonly IReadOnlyList<string> All =
        [.. Modules.SelectMany(m => m.Leaves), .. Groups.SelectMany(g => g.Permissions).Select(p => p.Code)];

    private static readonly FrozenDictionary<string, int> Order =
        All.Select((code, i) => (code, i)).ToFrozenDictionary(x => x.code, x => x.i, StringComparer.Ordinal);

    public static IEnumerable<ScreenNode> Screens => Modules.SelectMany(m => m.Screens);

    private static readonly FrozenDictionary<string, ScreenNode> ByTab = Screens.ToFrozenDictionary(s => s.Tab, StringComparer.Ordinal);

    private static readonly FrozenDictionary<string, ReportNode> ByReportId = Screens.SelectMany(s => s.Reports)
        .Where(r => !r.IsSummary)
        .SelectMany(r => (r.ReportIds ?? [r.Id]).Select(id => (Id: id, Node: r)))
        .Concat(OverviewSources.Select(o => (Id: o.Key, Node: Screens.SelectMany(s => s.Reports).Single(r => r.Code == o.Value))))
        .ToFrozenDictionary(x => x.Id, x => x.Node, StringComparer.Ordinal);

    public static bool Exists(string code) => Order.ContainsKey(code);

    /// <summary>
    /// Nút của module Điều hành (v1.19). Id thẻ = mã gốc thay "." bằng "_" (<c>opc.pd_plan</c> → <c>opc_pd_plan</c>), không phải phần sau
    /// module như các module cũ: <c>pd_plan</c>, <c>now_occupancy</c>, <c>now_vessels</c>, <c>now_compare</c> có ở cả opc lẫn opr, mà id thẻ
    /// phải duy nhất toàn danh mục (lọc quyền theo id, Yêu thích suy màn từ id). Câu hỏi mở cho CR7 (bàn giao MODRIC 21/12/2026).
    /// </summary>
    private static ReportNode Ops(string code, string name, bool exportable = true, IReadOnlyList<string>? reportIds = null) =>
        new(code, name, exportable, code.Replace('.', '_'), reportIds);

    /// <summary>Màn số liệu theo mã tab; null với <c>overview</c> (không có mã riêng) và tab lạ.</summary>
    public static ScreenNode? Screen(string tab) => ByTab.GetValueOrDefault(tab);

    /// <summary>Nút quyết định ai thấy báo cáo <paramref name="reportId"/> (cả <c>ov_*</c>); null nếu báo cáo không có trong danh mục.</summary>
    public static ReportNode? Report(string reportId) => ByReportId.GetValueOrDefault(reportId);

    /// <summary>Mọi mã lá của các nút có mã gốc bắt đầu bằng <paramref name="prefix"/> (vd <c>"container."</c>, <c>"hr.wf_"</c>).</summary>
    public static IEnumerable<string> LeavesOf(string prefix) => Screens.SelectMany(s => s.Reports)
        .Where(r => r.Code.StartsWith(prefix, StringComparison.Ordinal))
        .SelectMany(r => r.Leaves);

    /// <summary>Chỉ giữ mã có trong danh mục, bỏ trùng, xếp theo thứ tự danh mục.</summary>
    public static List<string> Ordered(IEnumerable<string?> codes) => codes
        .Where(c => c is not null && Order.ContainsKey(c))
        .Select(c => c!)
        .Distinct(StringComparer.Ordinal)
        .OrderBy(c => Order[c])
        .ToList();

    /// <summary>Cây cho <c>GET /api/admin/permissions</c> (contract mục 6). "Xem chi tiết" chưa có mã nên chỉ có trong <c>actions</c>.</summary>
    public static PermissionTreeDto Tree() => new(
        [
            new(View, "Xem", "active"),
            new(Export, "Xuất Excel/PDF", "active"),
            new("detail", "Xem chi tiết", "coming_soon"),
        ],
        Modules.Select(m => new PermissionModuleDto(
            m.Code, m.Name, m.ComingSoon ? "coming_soon" : "active",
            m.Screens.Select(s => new PermissionScreenDto(s.Tab, s.Name, s.Reports.Select(r => new PermissionReportDto(
                r.Code, r.Name, r.Leaves.Select(code => new PermissionLeafDto(code, code[(code.LastIndexOf('.') + 1)..])).ToList())).ToList())).ToList(),
            m.Scope?.Select(s => new PermissionNameDto(s.Code, s.Name)).ToList())).ToList(),
        Groups.Select(g => new PermissionGroupDto(g.Code, g.Name, g.Permissions.Select(p => new PermissionNameDto(p.Code, p.Name)).ToList())).ToList());
}
