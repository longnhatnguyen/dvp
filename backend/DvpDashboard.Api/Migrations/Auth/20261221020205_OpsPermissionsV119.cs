using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Auth
{
    /// <summary>
    /// Contract v1.19 mục 20.2: cấp mã của 2 module Điều hành cho vai trò đã có. Vai trò có <c>container.tp_summary.view</c> nhận mọi mã
    /// <c>opc.*</c> (view, export) và <c>opc.scope.plate</c>; vai trò có <c>roro.rr_summary.view</c> nhận mọi mã <c>opr.*</c>; vai trò hệ
    /// thống nhận <c>data.targets</c>. DB mới thì AuthSeeder gán cùng tập cho vai trò mẫu.
    /// </summary>
    /// <remarks>
    /// Mã chép cứng, không đọc PermissionCatalog (danh mục đổi sau này không được làm đổi migration đã chạy). So khớp bằng collation nhị phân
    /// như v1.16: ClaimValue dùng collation không phân biệt hoa thường. INSERT … WHERE NOT EXISTS nên chạy lại không sinh trùng; vai trò được
    /// thêm mã nhận ConcurrencyStamp mới (form vai trò mở từ trước lưu lại nhận 409). Không đổi SecurityStamp tài khoản, không ghi nhật ký.
    /// Down chỉ thu hẹp: xoá các mã mới khỏi mọi vai trò.
    /// </remarks>
    public partial class OpsPermissionsV119 : Migration
    {
        private static readonly string[] OpcCodes =
        [
            "opc.now_summary.view",
            "opc.now_vessels.view", "opc.now_vessels.export",
            "opc.now_compare.view", "opc.now_compare.export",
            "opc.now_trucks.view", "opc.now_trucks.export",
            "opc.now_occupancy.view", "opc.now_occupancy.export",
            "opc.now_stock_type.view", "opc.now_stock_type.export",
            "opc.now_stock_line.view", "opc.now_stock_line.export",
            "opc.pd_summary.view",
            "opc.pd_plan.view", "opc.pd_plan.export",
            "opc.pd_lines.view", "opc.pd_lines.export",
            "opc.pd_productivity.view", "opc.pd_productivity.export",
            "opc.pd_cy.view", "opc.pd_cy.export",
            "opc.scope.plate",
        ];

        private static readonly string[] OprCodes =
        [
            "opr.now_summary.view",
            "opr.now_vessels.view", "opr.now_vessels.export",
            "opr.now_occupancy.view", "opr.now_occupancy.export",
            "opr.now_stock_maker.view", "opr.now_stock_maker.export",
            "opr.now_compare.view", "opr.now_compare.export",
            "opr.pd_summary.view",
            "opr.pd_plan.view", "opr.pd_plan.export",
            "opr.pd_makers.view", "opr.pd_makers.export",
        ];

        private const string DataTargets = "data.targets";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(Grant(HasCode("container.tp_summary.view"), OpcCodes));
            migrationBuilder.Sql(Grant(HasCode("roro.rr_summary.view"), OprCodes));
            migrationBuilder.Sql(Grant("r.IsSystem = 1", [DataTargets]));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            string[] all = [.. OpcCodes, .. OprCodes, DataTargets];
            migrationBuilder.Sql($"""
                UPDATE r SET ConcurrencyStamp = CONVERT(nvarchar(36), NEWID())
                FROM auth.AspNetRoles AS r
                WHERE EXISTS (
                    SELECT 1 FROM auth.AspNetRoleClaims AS c
                    WHERE c.RoleId = r.Id AND c.ClaimType = N'perm' AND c.ClaimValue COLLATE Latin1_General_BIN2 IN ({List(all)}));

                DELETE FROM auth.AspNetRoleClaims
                WHERE ClaimType = N'perm' AND ClaimValue COLLATE Latin1_General_BIN2 IN ({List(all)});
                """);
        }

        /// <summary>Điều kiện "vai trò r có mã này" (so từng ký tự).</summary>
        private static string HasCode(string code) => $"""
            EXISTS (SELECT 1 FROM auth.AspNetRoleClaims AS t
                    WHERE t.RoleId = r.Id AND t.ClaimType = N'perm' AND t.ClaimValue COLLATE Latin1_General_BIN2 = N'{code}')
            """;

        /// <summary>
        /// Vai trò thoả <paramref name="where"/> mà thiếu ít nhất 1 mã thì nhận stamp mới, rồi chèn mã còn thiếu. Mã cố định trong code (không
        /// phải đầu vào ngoài) nên ghép thẳng vào SQL.
        /// </summary>
        private static string Grant(string where, string[] codes) => $"""
            UPDATE r SET ConcurrencyStamp = CONVERT(nvarchar(36), NEWID())
            FROM auth.AspNetRoles AS r
            WHERE {where} AND EXISTS (
                SELECT 1 FROM (VALUES {Values(codes)}) AS n (Code)
                WHERE NOT EXISTS (
                    SELECT 1 FROM auth.AspNetRoleClaims AS c
                    WHERE c.RoleId = r.Id AND c.ClaimType = N'perm' AND c.ClaimValue COLLATE Latin1_General_BIN2 = n.Code));

            INSERT INTO auth.AspNetRoleClaims (RoleId, ClaimType, ClaimValue)
            SELECT r.Id, N'perm', n.Code
            FROM auth.AspNetRoles AS r
            CROSS JOIN (VALUES {Values(codes)}) AS n (Code)
            WHERE {where} AND NOT EXISTS (
                SELECT 1 FROM auth.AspNetRoleClaims AS c
                WHERE c.RoleId = r.Id AND c.ClaimType = N'perm' AND c.ClaimValue COLLATE Latin1_General_BIN2 = n.Code);
            """;

        private static string Values(string[] codes) => string.Join(", ", codes.Select(c => $"(N'{c}')"));

        private static string List(string[] codes) => string.Join(", ", codes.Select(c => $"N'{c}'"));
    }
}
