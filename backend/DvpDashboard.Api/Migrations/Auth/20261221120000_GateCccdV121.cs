using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Auth
{
    /// <summary>
    /// Contract v1.21 mục 22.2: thay 5 mã <c>gate.*</c> của v1.20 (chưa từng mở số liệu nào) bằng <c>gate.gt_history.*</c>,
    /// <c>gate.gt_stats.*</c>; vai trò hệ thống nhận thêm <c>gate.scan</c>. DB mới thì AuthSeeder gán cùng tập cho vai trò mẫu.
    /// </summary>
    /// <remarks>
    /// Cùng khuôn GatePermissionsV120: mã chép cứng (không đọc PermissionCatalog), so khớp collation nhị phân, INSERT … WHERE NOT EXISTS nên
    /// chạy lại không sinh trùng, chỉ vai trò thật sự đổi mã mới nhận ConcurrencyStamp mới. Tập vai trò cần đổi được chốt vào biến bảng
    /// trước khi xoá mã cũ (sau bước xoá thì không còn biết vai trò nào từng có). Cả lô là 1 câu lệnh: biến bảng sống hết lô.
    /// </remarks>
    public partial class GateCccdV121 : Migration
    {
        private static readonly string[] OldCodes =
        [
            "gate.gt_summary.view",
            "gate.gt_trucks.view", "gate.gt_trucks.export",
            "gate.gt_containers.view", "gate.gt_containers.export",
        ];

        private static readonly string[] NewCodes =
        [
            "gate.gt_history.view", "gate.gt_history.export",
            "gate.gt_stats.view", "gate.gt_stats.export",
        ];

        private const string GateScan = "gate.scan";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                DECLARE @old TABLE (Id nvarchar(450) PRIMARY KEY);
                DECLARE @sys TABLE (Id nvarchar(450) PRIMARY KEY);

                INSERT INTO @old (Id)
                SELECT DISTINCT c.RoleId FROM auth.AspNetRoleClaims AS c
                WHERE c.ClaimType = N'perm' AND c.ClaimValue COLLATE Latin1_General_BIN2 IN ({List(OldCodes)});

                INSERT INTO @sys (Id)
                SELECT r.Id FROM auth.AspNetRoles AS r
                WHERE r.IsSystem = 1 AND NOT EXISTS (
                    SELECT 1 FROM auth.AspNetRoleClaims AS c
                    WHERE c.RoleId = r.Id AND c.ClaimType = N'perm' AND c.ClaimValue COLLATE Latin1_General_BIN2 = N'{GateScan}');

                UPDATE r SET ConcurrencyStamp = CONVERT(nvarchar(36), NEWID())
                FROM auth.AspNetRoles AS r
                WHERE r.Id IN (SELECT Id FROM @old) OR r.Id IN (SELECT Id FROM @sys);

                INSERT INTO auth.AspNetRoleClaims (RoleId, ClaimType, ClaimValue)
                SELECT o.Id, N'perm', n.Code
                FROM @old AS o
                CROSS JOIN (VALUES {Values(NewCodes)}) AS n (Code)
                WHERE NOT EXISTS (
                    SELECT 1 FROM auth.AspNetRoleClaims AS c
                    WHERE c.RoleId = o.Id AND c.ClaimType = N'perm' AND c.ClaimValue COLLATE Latin1_General_BIN2 = n.Code);

                DELETE FROM auth.AspNetRoleClaims
                WHERE ClaimType = N'perm' AND ClaimValue COLLATE Latin1_General_BIN2 IN ({List(OldCodes)});

                INSERT INTO auth.AspNetRoleClaims (RoleId, ClaimType, ClaimValue)
                SELECT s.Id, N'perm', N'{GateScan}' FROM @sys AS s;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                DECLARE @new TABLE (Id nvarchar(450) PRIMARY KEY);
                DECLARE @changed TABLE (Id nvarchar(450) PRIMARY KEY);

                INSERT INTO @new (Id)
                SELECT DISTINCT c.RoleId FROM auth.AspNetRoleClaims AS c
                WHERE c.ClaimType = N'perm' AND c.ClaimValue COLLATE Latin1_General_BIN2 IN ({List(NewCodes)});

                INSERT INTO @changed (Id)
                SELECT DISTINCT c.RoleId FROM auth.AspNetRoleClaims AS c
                WHERE c.ClaimType = N'perm' AND c.ClaimValue COLLATE Latin1_General_BIN2 IN ({List([.. NewCodes, GateScan])});

                UPDATE r SET ConcurrencyStamp = CONVERT(nvarchar(36), NEWID())
                FROM auth.AspNetRoles AS r
                WHERE r.Id IN (SELECT Id FROM @changed);

                INSERT INTO auth.AspNetRoleClaims (RoleId, ClaimType, ClaimValue)
                SELECT o.Id, N'perm', n.Code
                FROM @new AS o
                CROSS JOIN (VALUES {Values(OldCodes)}) AS n (Code)
                WHERE NOT EXISTS (
                    SELECT 1 FROM auth.AspNetRoleClaims AS c
                    WHERE c.RoleId = o.Id AND c.ClaimType = N'perm' AND c.ClaimValue COLLATE Latin1_General_BIN2 = n.Code);

                DELETE FROM auth.AspNetRoleClaims
                WHERE ClaimType = N'perm' AND ClaimValue COLLATE Latin1_General_BIN2 IN ({List([.. NewCodes, GateScan])});
                """);
        }

        // Mã cố định trong code (không phải đầu vào ngoài) nên ghép thẳng vào SQL.
        private static string Values(IEnumerable<string> codes) => string.Join(", ", codes.Select(c => $"(N'{c}')"));

        private static string List(IEnumerable<string> codes) => string.Join(", ", codes.Select(c => $"N'{c}'"));
    }
}
