using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Auth
{
    /// <summary>
    /// Contract v1.16 mục 18: chức vụ, nhóm người dùng, cài đặt bảo mật, cột User-Agent của nhật ký; thêm 3 mã quản trị
    /// (<c>admin:settings</c>, <c>admin:org</c>, <c>admin:groups</c>) cho vai trò hệ thống của DB đã có (DB mới thì AuthSeeder gán).
    /// </summary>
    /// <remarks>
    /// Mã chép cứng, không đọc PermissionCatalog (danh mục đổi sau này không được làm đổi migration đã chạy). So khớp bằng collation nhị phân:
    /// ClaimValue dùng collation không phân biệt hoa thường, "ADMIN:ORG" sửa tay không được tính là đã có mã. INSERT … WHERE NOT EXISTS nên
    /// chạy lại không sinh trùng; vai trò được thêm mã nhận ConcurrencyStamp mới (form vai trò mở từ trước lưu lại nhận 409). Không đổi
    /// SecurityStamp tài khoản, không ghi nhật ký. Chức vụ mẫu seed ở AuthSeeder khi bảng rỗng.
    /// </remarks>
    public partial class AdminExtrasV116 : Migration
    {
        private static readonly string[] NewAdminCodes = ["admin:settings", "admin:org", "admin:groups"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "UserAgent",
                schema: "auth",
                table: "AuditEntries",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PositionCode",
                schema: "auth",
                table: "AspNetUsers",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Groups",
                schema: "auth",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    NameNormalized = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Groups", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Positions",
                schema: "auth",
                columns: table => new
                {
                    Code = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Active = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Positions", x => x.Code);
                });

            migrationBuilder.CreateTable(
                name: "SecuritySettings",
                schema: "auth",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    SessionMinutes = table.Column<int>(type: "int", nullable: false),
                    SlidingSession = table.Column<bool>(type: "bit", nullable: false),
                    LockoutAttempts = table.Column<int>(type: "int", nullable: false),
                    LockoutMinutes = table.Column<int>(type: "int", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecuritySettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GroupMembers",
                schema: "auth",
                columns: table => new
                {
                    GroupId = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroupMembers", x => new { x.GroupId, x.UserId });
                    table.ForeignKey(
                        name: "FK_GroupMembers_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "auth",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GroupMembers_Groups_GroupId",
                        column: x => x.GroupId,
                        principalSchema: "auth",
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GroupRoles",
                schema: "auth",
                columns: table => new
                {
                    GroupId = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: false),
                    RoleId = table.Column<string>(type: "nvarchar(450)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroupRoles", x => new { x.GroupId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_GroupRoles_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "auth",
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroupRoles_Groups_GroupId",
                        column: x => x.GroupId,
                        principalSchema: "auth",
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_PositionCode",
                schema: "auth",
                table: "AspNetUsers",
                column: "PositionCode");

            migrationBuilder.CreateIndex(
                name: "IX_GroupMembers_UserId",
                schema: "auth",
                table: "GroupMembers",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_GroupRoles_RoleId",
                schema: "auth",
                table: "GroupRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_Groups_NameNormalized",
                schema: "auth",
                table: "Groups",
                column: "NameNormalized",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AspNetUsers_Positions_PositionCode",
                schema: "auth",
                table: "AspNetUsers",
                column: "PositionCode",
                principalSchema: "auth",
                principalTable: "Positions",
                principalColumn: "Code",
                onDelete: ReferentialAction.Restrict);

            foreach (var code in NewAdminCodes)
            {
                // Mã cố định trong code (không phải đầu vào ngoài) nên ghép thẳng vào SQL.
                migrationBuilder.Sql($"""
                    UPDATE r SET ConcurrencyStamp = CONVERT(nvarchar(36), NEWID())
                    FROM auth.AspNetRoles AS r
                    WHERE r.IsSystem = 1 AND NOT EXISTS (
                        SELECT 1 FROM auth.AspNetRoleClaims AS c
                        WHERE c.RoleId = r.Id AND c.ClaimType = N'perm' AND c.ClaimValue COLLATE Latin1_General_BIN2 = N'{code}');

                    INSERT INTO auth.AspNetRoleClaims (RoleId, ClaimType, ClaimValue)
                    SELECT r.Id, N'perm', N'{code}'
                    FROM auth.AspNetRoles AS r
                    WHERE r.IsSystem = 1 AND NOT EXISTS (
                        SELECT 1 FROM auth.AspNetRoleClaims AS c
                        WHERE c.RoleId = r.Id AND c.ClaimType = N'perm' AND c.ClaimValue COLLATE Latin1_General_BIN2 = N'{code}');
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Mã không có trước v1.16: bỏ khỏi mọi vai trò (chỉ thu hẹp quyền), vai trò bị đổi nhận ConcurrencyStamp mới.
            foreach (var code in NewAdminCodes)
            {
                migrationBuilder.Sql($"""
                    UPDATE r SET ConcurrencyStamp = CONVERT(nvarchar(36), NEWID())
                    FROM auth.AspNetRoles AS r
                    WHERE EXISTS (
                        SELECT 1 FROM auth.AspNetRoleClaims AS c
                        WHERE c.RoleId = r.Id AND c.ClaimType = N'perm' AND c.ClaimValue COLLATE Latin1_General_BIN2 = N'{code}');

                    DELETE FROM auth.AspNetRoleClaims
                    WHERE ClaimType = N'perm' AND ClaimValue COLLATE Latin1_General_BIN2 = N'{code}';
                    """);
            }

            migrationBuilder.DropForeignKey(
                name: "FK_AspNetUsers_Positions_PositionCode",
                schema: "auth",
                table: "AspNetUsers");

            migrationBuilder.DropTable(
                name: "GroupMembers",
                schema: "auth");

            migrationBuilder.DropTable(
                name: "GroupRoles",
                schema: "auth");

            migrationBuilder.DropTable(
                name: "Positions",
                schema: "auth");

            migrationBuilder.DropTable(
                name: "SecuritySettings",
                schema: "auth");

            migrationBuilder.DropTable(
                name: "Groups",
                schema: "auth");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_PositionCode",
                schema: "auth",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "UserAgent",
                schema: "auth",
                table: "AuditEntries");

            migrationBuilder.DropColumn(
                name: "PositionCode",
                schema: "auth",
                table: "AspNetUsers");
        }
    }
}
