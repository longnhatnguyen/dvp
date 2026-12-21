using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Auth
{
    /// <summary>
    /// Contract v1.20 mục 21.2: vai trò có <c>container.tp_summary.view</c> nhận mọi mã <c>gate.*</c> (view, export) của module Quản lý vào
    /// ra. DB mới thì AuthSeeder gán cùng tập cho vai trò mẫu.
    /// </summary>
    /// <remarks>
    /// Cùng khuôn OpsPermissionsV119: mã chép cứng (không đọc PermissionCatalog), so khớp collation nhị phân, INSERT … WHERE NOT EXISTS nên
    /// chạy lại không sinh trùng, vai trò được thêm mã nhận ConcurrencyStamp mới. Down chỉ thu hẹp: xoá các mã gate.* khỏi mọi vai trò.
    /// </remarks>
    public partial class GatePermissionsV120 : Migration
    {
        private static readonly string[] GateCodes =
        [
            "gate.gt_summary.view",
            "gate.gt_trucks.view", "gate.gt_trucks.export",
            "gate.gt_containers.view", "gate.gt_containers.export",
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                UPDATE r SET ConcurrencyStamp = CONVERT(nvarchar(36), NEWID())
                FROM auth.AspNetRoles AS r
                WHERE {HasTpSummary} AND EXISTS (
                    SELECT 1 FROM (VALUES {Values()}) AS n (Code)
                    WHERE NOT EXISTS (
                        SELECT 1 FROM auth.AspNetRoleClaims AS c
                        WHERE c.RoleId = r.Id AND c.ClaimType = N'perm' AND c.ClaimValue COLLATE Latin1_General_BIN2 = n.Code));

                INSERT INTO auth.AspNetRoleClaims (RoleId, ClaimType, ClaimValue)
                SELECT r.Id, N'perm', n.Code
                FROM auth.AspNetRoles AS r
                CROSS JOIN (VALUES {Values()}) AS n (Code)
                WHERE {HasTpSummary} AND NOT EXISTS (
                    SELECT 1 FROM auth.AspNetRoleClaims AS c
                    WHERE c.RoleId = r.Id AND c.ClaimType = N'perm' AND c.ClaimValue COLLATE Latin1_General_BIN2 = n.Code);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                UPDATE r SET ConcurrencyStamp = CONVERT(nvarchar(36), NEWID())
                FROM auth.AspNetRoles AS r
                WHERE EXISTS (
                    SELECT 1 FROM auth.AspNetRoleClaims AS c
                    WHERE c.RoleId = r.Id AND c.ClaimType = N'perm' AND c.ClaimValue COLLATE Latin1_General_BIN2 IN ({List()}));

                DELETE FROM auth.AspNetRoleClaims
                WHERE ClaimType = N'perm' AND ClaimValue COLLATE Latin1_General_BIN2 IN ({List()});
                """);
        }

        /// <summary>Điều kiện "vai trò r có container.tp_summary.view" (so từng ký tự).</summary>
        private const string HasTpSummary = """
            EXISTS (SELECT 1 FROM auth.AspNetRoleClaims AS t
                    WHERE t.RoleId = r.Id AND t.ClaimType = N'perm' AND t.ClaimValue COLLATE Latin1_General_BIN2 = N'container.tp_summary.view')
            """;

        // Mã cố định trong code (không phải đầu vào ngoài) nên ghép thẳng vào SQL.
        private static string Values() => string.Join(", ", GateCodes.Select(c => $"(N'{c}')"));

        private static string List() => string.Join(", ", GateCodes.Select(c => $"N'{c}'"));
    }
}
