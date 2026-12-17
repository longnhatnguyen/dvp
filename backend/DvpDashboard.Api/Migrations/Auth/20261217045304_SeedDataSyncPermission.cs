using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Auth
{
    /// <summary>
    /// Contract v1.4: thêm quyền data:sync cho vai trò hệ thống của DB đã có từ trước (DB mới thì AuthSeeder đã gán).
    /// Chạy đúng 1 lần theo lịch sử migration: admin gỡ quyền này đi thì không tự thêm lại.
    /// Đổi ConcurrencyStamp để form vai trò đang mở (danh sách quyền cũ) lưu đè sẽ nhận 409 thay vì âm thầm gỡ quyền vừa thêm.
    /// </summary>
    public partial class SeedDataSyncPermission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE r SET ConcurrencyStamp = CONVERT(nvarchar(36), NEWID())
                FROM auth.AspNetRoles AS r
                WHERE r.IsSystem = 1 AND NOT EXISTS (
                    SELECT 1 FROM auth.AspNetRoleClaims AS c WHERE c.RoleId = r.Id AND c.ClaimType = N'perm' AND c.ClaimValue = N'data:sync');

                INSERT INTO auth.AspNetRoleClaims (RoleId, ClaimType, ClaimValue)
                SELECT r.Id, N'perm', N'data:sync'
                FROM auth.AspNetRoles AS r
                WHERE r.IsSystem = 1 AND NOT EXISTS (
                    SELECT 1 FROM auth.AspNetRoleClaims AS c WHERE c.RoleId = r.Id AND c.ClaimType = N'perm' AND c.ClaimValue = N'data:sync');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM auth.AspNetRoleClaims WHERE ClaimType = N'perm' AND ClaimValue = N'data:sync';");
        }
    }
}
