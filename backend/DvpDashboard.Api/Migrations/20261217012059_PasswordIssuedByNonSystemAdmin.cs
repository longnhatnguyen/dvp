using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations
{
    /// <inheritdoc />
    public partial class PasswordIssuedByNonSystemAdmin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "PasswordIssuedByNonSystemAdmin",
                table: "AspNetUsers",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            // DB có sẵn không biết ai cấp mật khẩu hiện tại. Tài khoản còn mật khẩu tạm và không giữ vai trò hệ thống: coi như do người
            // không giữ vai trò hệ thống cấp (bảo thủ, giữ đúng phạm vi chặn của v1.2). Tài khoản seed ở DB mới được tạo sau migration,
            // cờ tắt; tài khoản đã tự đổi mật khẩu thì không suy ra được, để tắt.
            migrationBuilder.Sql("""
                UPDATE AspNetUsers SET PasswordIssuedByNonSystemAdmin = 1
                WHERE MustChangePassword = 1
                  AND Id NOT IN (SELECT ur.UserId FROM AspNetUserRoles ur JOIN AspNetRoles r ON r.Id = ur.RoleId WHERE r.IsSystem = 1);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PasswordIssuedByNonSystemAdmin",
                table: "AspNetUsers");
        }
    }
}
