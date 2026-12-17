using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Port
{
    /// <inheritdoc />
    public partial class AddSyncSchedule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SyncSchedule",
                schema: "port",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    IntervalHours = table.Column<int>(type: "int", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SyncSchedule", x => x.Id);
                });

            migrationBuilder.InsertData(
                schema: "port",
                table: "SyncSchedule",
                columns: new[] { "Id", "Enabled", "IntervalHours", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[] { 1, false, 2, null, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SyncSchedule",
                schema: "port");
        }
    }
}
