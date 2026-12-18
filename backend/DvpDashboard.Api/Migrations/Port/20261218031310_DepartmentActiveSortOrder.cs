using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Port
{
    /// <summary>
    /// Contract v1.16 mục 18.3: phòng ban thành danh mục sửa được. Phòng đã có giữ nguyên mã, tên và đang dùng (<c>Active</c> = 1);
    /// thứ tự hiển thị giữ như trước (theo khoá Id, là thứ tự seed).
    /// </summary>
    public partial class DepartmentActiveSortOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Active",
                schema: "port",
                table: "Departments",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                schema: "port",
                table: "Departments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql("UPDATE port.Departments SET SortOrder = CONVERT(int, Id);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Active",
                schema: "port",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                schema: "port",
                table: "Departments");
        }
    }
}
