using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Auth
{
    /// <summary>
    /// Contract v1.9 mục 4.4: chuyển quyền theo màn (<c>tab:*</c>, <c>data:sync</c>) sang mã lá 3 cấp, không thừa không thiếu quyền.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>Mã chép cứng ở đây, không đọc <c>PermissionCatalog</c>: danh mục sau này đổi thì migration đã chạy vẫn phải ra đúng kết quả cũ.</item>
    /// <item>So khớp mã bằng collation nhị phân (Latin1_General_BIN2): cột ClaimValue dùng collation mặc định không phân biệt hoa thường, mà
    /// v1.8 so khớp đúng ký tự. "TAB:THROUGHPUT" sửa tay trong DB không mở gì ở v1.8 thì cũng không được chuyển thành quyền ở đây.</item>
    /// <item>Idempotent: chạy lại thì không còn mã cũ nên không làm gì; NOT EXISTS chống trùng. EF chạy cả migration trong 1 transaction.</item>
    /// <item>Vai trò bị đổi claim nhận ConcurrencyStamp mới: form vai trò mở từ trước lưu lại nhận 409. Không đổi SecurityStamp tài khoản
    /// (đổi là đăng xuất mọi người); claims cũ trong cookie tự làm mới trong ≤ 1 phút. Không ghi nhật ký.</item>
    /// <item>Down chỉ thu hẹp (CR7 chốt 17/12/2026): vai trò chỉ có roro.* mất quyền RoRo, không tự được mở cả màn Sản lượng.</item>
    /// </list>
    /// </remarks>
    public partial class Rbac3Level : Migration
    {
        private const string Binary = "Latin1_General_BIN2";

        private static readonly string[] Throughput =
        [
            "container.tp_summary.view",
            "container.tp_monthly.view", "container.tp_monthly.export",
            "container.tp_mix.view", "container.tp_mix.export",
            "container.tp_lines.view", "container.tp_lines.export",
            "container.tp_calendar.view", "container.tp_calendar.export",
            "container.tp_calls.view", "container.tp_calls.export",
        ];

        /// <summary>v1.7: RoRo đi theo quyền Sản lượng, nên tab:throughput cũ cũng mở RoRo.</summary>
        private static readonly string[] Roro =
        [
            "roro.rr_summary.view",
            "roro.rr_units.view", "roro.rr_units.export",
            "roro.rr_tonnes.view", "roro.rr_tonnes.export",
            "roro.rr_calls.view", "roro.rr_calls.export",
            "roro.rr_mix.view", "roro.rr_mix.export",
            "roro.rr_operators.view", "roro.rr_operators.export",
        ];

        private static readonly string[] Operations =
        [
            "container.op_summary.view",
            "container.op_productivity.view", "container.op_productivity.export",
            "container.op_vessel_time.view", "container.op_vessel_time.export",
            "container.op_occupancy.view", "container.op_occupancy.export",
            "container.op_dwell.view", "container.op_dwell.export",
            "container.op_truck.view", "container.op_truck.export",
        ];

        private static readonly string[] Finance =
        [
            "finance.fn_summary.view",
            "finance.fn_revenue.view", "finance.fn_revenue.export",
            "finance.fn_unit.view", "finance.fn_unit.export",
        ];

        private static readonly string[] Workforce =
        [
            "hr.wf_summary.view",
            "hr.wf_productivity.view", "hr.wf_productivity.export",
            "hr.wf_headcount.view", "hr.wf_headcount.export",
        ];

        private static readonly string[] WorkforceViews = ["hr.wf_summary.view", "hr.wf_productivity.view", "hr.wf_headcount.view"];

        private const string ScopeAll = "hr.scope.all";
        private const string ScopeOwn = "hr.scope.own";
        private const string OldWorkforceAll = "tab:workforce:all";
        private const string OldWorkforceOwn = "tab:workforce:own";

        /// <summary>Mã cũ → mã mới (contract mục 4.4). Mọi báo cáo cấp cả view lẫn export: trước v1.9 ai xem màn cũng tải được Excel.</summary>
        private static readonly (string Old, string[] New)[] Up19 =
        [
            ("tab:throughput", [.. Throughput, .. Roro]),
            ("tab:operations", Operations),
            ("tab:finance", Finance),
            (OldWorkforceAll, [ScopeAll, .. Workforce]),
            (OldWorkforceOwn, [ScopeOwn, .. Workforce]),
            ("data:sync", ["data.sync"]),
        ];

        /// <summary>Mã mới → mã cũ khi Down, cho các luật "có ít nhất 1 mã". Phạm vi Nhân sự cần cả phạm vi lẫn 1 mã view: viết riêng.</summary>
        private static readonly (string Old, string[] Any)[] Down18 =
        [
            ("tab:throughput", Throughput),
            ("tab:operations", Operations),
            ("tab:finance", Finance),
            ("data:sync", ["data.sync"]),
        ];

        private static readonly string[] NewCodes = [.. Throughput, .. Roro, .. Operations, .. Finance, .. Workforce, ScopeAll, ScopeOwn, "data.sync"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                DECLARE @map TABLE (OldCode nvarchar(64) COLLATE {Binary} NOT NULL, NewCode nvarchar(64) COLLATE {Binary} NOT NULL);
                INSERT INTO @map (OldCode, NewCode) VALUES {Values(Up19.SelectMany(m => m.New.Select(n => (m.Old, n))))};

                DECLARE @changed TABLE (RoleId nvarchar(450) NOT NULL PRIMARY KEY);
                INSERT INTO @changed (RoleId)
                SELECT DISTINCT c.RoleId FROM auth.AspNetRoleClaims AS c
                WHERE c.ClaimType = N'perm' AND c.ClaimValue COLLATE {Binary} IN (SELECT OldCode FROM @map);

                -- Vai trò có cả hai phạm vi cũ (chỉ khi sửa tay DB) tính là mọi phòng như v1.8: không thêm hr.scope.own.
                INSERT INTO auth.AspNetRoleClaims (RoleId, ClaimType, ClaimValue)
                SELECT DISTINCT c.RoleId, N'perm', m.NewCode
                FROM auth.AspNetRoleClaims AS c
                JOIN @map AS m ON m.OldCode = c.ClaimValue COLLATE {Binary}
                WHERE c.ClaimType = N'perm'
                  AND NOT (m.NewCode = N'{ScopeOwn}' AND EXISTS (
                      SELECT 1 FROM auth.AspNetRoleClaims AS a
                      WHERE a.RoleId = c.RoleId AND a.ClaimType = N'perm' AND a.ClaimValue COLLATE {Binary} = N'{OldWorkforceAll}'))
                  AND NOT EXISTS (
                      SELECT 1 FROM auth.AspNetRoleClaims AS e
                      WHERE e.RoleId = c.RoleId AND e.ClaimType = N'perm' AND e.ClaimValue COLLATE {Binary} = m.NewCode);

                DELETE FROM auth.AspNetRoleClaims
                WHERE ClaimType = N'perm' AND ClaimValue COLLATE {Binary} IN (SELECT OldCode FROM @map);

                UPDATE r SET ConcurrencyStamp = CONVERT(nvarchar(36), NEWID())
                FROM auth.AspNetRoles AS r
                WHERE r.Id IN (SELECT RoleId FROM @changed);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                DECLARE @new TABLE (Code nvarchar(64) COLLATE {Binary} NOT NULL PRIMARY KEY);
                INSERT INTO @new (Code) VALUES {Values(NewCodes)};

                DECLARE @rule TABLE (OldCode nvarchar(64) COLLATE {Binary} NOT NULL, Code nvarchar(64) COLLATE {Binary} NOT NULL);
                INSERT INTO @rule (OldCode, Code) VALUES {Values(Down18.SelectMany(r => r.Any.Select(c => (r.Old, c))))};

                DECLARE @back TABLE (RoleId nvarchar(450) NOT NULL, OldCode nvarchar(64) COLLATE {Binary} NOT NULL);
                INSERT INTO @back (RoleId, OldCode)
                SELECT DISTINCT c.RoleId, r.OldCode
                FROM auth.AspNetRoleClaims AS c
                JOIN @rule AS r ON r.Code = c.ClaimValue COLLATE {Binary}
                WHERE c.ClaimType = N'perm';

                -- Phạm vi Nhân sự cũ cần cả phạm vi lẫn ít nhất 1 báo cáo Nhân sự được xem; có cả hai phạm vi thì chỉ lấy mọi phòng.
                INSERT INTO @back (RoleId, OldCode)
                SELECT DISTINCT s.RoleId,
                       CASE WHEN s.ClaimValue COLLATE {Binary} = N'{ScopeAll}' THEN N'{OldWorkforceAll}' ELSE N'{OldWorkforceOwn}' END
                FROM auth.AspNetRoleClaims AS s
                WHERE s.ClaimType = N'perm' AND s.ClaimValue COLLATE {Binary} IN (N'{ScopeAll}', N'{ScopeOwn}')
                  AND EXISTS (
                      SELECT 1 FROM auth.AspNetRoleClaims AS v
                      WHERE v.RoleId = s.RoleId AND v.ClaimType = N'perm' AND v.ClaimValue COLLATE {Binary} IN ({List(WorkforceViews)}))
                  AND NOT (s.ClaimValue COLLATE {Binary} = N'{ScopeOwn}' AND EXISTS (
                      SELECT 1 FROM auth.AspNetRoleClaims AS a
                      WHERE a.RoleId = s.RoleId AND a.ClaimType = N'perm' AND a.ClaimValue COLLATE {Binary} = N'{ScopeAll}'));

                DECLARE @changed TABLE (RoleId nvarchar(450) NOT NULL PRIMARY KEY);
                INSERT INTO @changed (RoleId)
                SELECT DISTINCT c.RoleId FROM auth.AspNetRoleClaims AS c
                WHERE c.ClaimType = N'perm' AND c.ClaimValue COLLATE {Binary} IN (SELECT Code FROM @new);

                INSERT INTO auth.AspNetRoleClaims (RoleId, ClaimType, ClaimValue)
                SELECT DISTINCT b.RoleId, N'perm', b.OldCode
                FROM @back AS b
                WHERE NOT EXISTS (
                    SELECT 1 FROM auth.AspNetRoleClaims AS e
                    WHERE e.RoleId = b.RoleId AND e.ClaimType = N'perm' AND e.ClaimValue COLLATE {Binary} = b.OldCode);

                DELETE FROM auth.AspNetRoleClaims
                WHERE ClaimType = N'perm' AND ClaimValue COLLATE {Binary} IN (SELECT Code FROM @new);

                UPDATE r SET ConcurrencyStamp = CONVERT(nvarchar(36), NEWID())
                FROM auth.AspNetRoles AS r
                WHERE r.Id IN (SELECT RoleId FROM @changed);
                """);
        }

        // Mã là hằng trong file này (chữ, số, dấu chấm, gạch dưới, dấu hai chấm), không lấy từ đầu vào ngoài: ghép vào SQL an toàn.
        private static string Values(IEnumerable<(string A, string B)> rows) => string.Join(", ", rows.Select(r => $"(N'{r.A}', N'{r.B}')"));

        private static string Values(IEnumerable<string> rows) => string.Join(", ", rows.Select(r => $"(N'{r}')"));

        private static string List(IEnumerable<string> codes) => string.Join(", ", codes.Select(c => $"N'{c}'"));
    }
}
