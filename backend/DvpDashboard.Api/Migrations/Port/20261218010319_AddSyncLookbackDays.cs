using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Port
{
    /// <inheritdoc />
    public partial class AddSyncLookbackDays : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LookbackDays",
                schema: "port",
                table: "SyncSchedule",
                type: "int",
                nullable: true);

            migrationBuilder.UpdateData(
                schema: "port",
                table: "SyncSchedule",
                keyColumn: "Id",
                keyValue: 1,
                column: "LookbackDays",
                value: null);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LookbackDays",
                schema: "port",
                table: "SyncSchedule");
        }
    }
}
