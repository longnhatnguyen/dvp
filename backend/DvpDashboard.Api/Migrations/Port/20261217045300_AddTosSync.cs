using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Port
{
    /// <inheritdoc />
    public partial class AddTosSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ContainerDaily",
                schema: "port",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkDate = table.Column<DateOnly>(type: "date", nullable: false),
                    WorkMonth = table.Column<DateOnly>(type: "date", nullable: false),
                    ShipKey = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Operator = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    JobType = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    CargoClass = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: false),
                    FullEmpty = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: false),
                    Size = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: false),
                    Boxes = table.Column<int>(type: "int", nullable: false),
                    Teu = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContainerDaily", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RoroDaily",
                schema: "port",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkDate = table.Column<DateOnly>(type: "date", nullable: false),
                    WorkMonth = table.Column<DateOnly>(type: "date", nullable: false),
                    ShipKey = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Operator = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    JobType = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    CargoClass = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: false),
                    Units = table.Column<int>(type: "int", nullable: false),
                    Tonnes = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoroDaily", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SyncRuns",
                schema: "port",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FinishedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    From = table.Column<DateOnly>(type: "date", nullable: false),
                    To = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ContainerRows = table.Column<int>(type: "int", nullable: false),
                    RoroRows = table.Column<int>(type: "int", nullable: false),
                    VesselRows = table.Column<int>(type: "int", nullable: false),
                    Error = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SyncRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VesselVisits",
                schema: "port",
                columns: table => new
                {
                    ShipKey = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ShipId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ShipYear = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true),
                    ShipVoy = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true),
                    Operator = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Berth = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    Ata = table.Column<DateTime>(type: "datetime2", nullable: true),
                    BerthDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Atd = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastWork = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DefaultPeriod = table.Column<DateOnly>(type: "date", nullable: false),
                    ManualPeriod = table.Column<DateOnly>(type: "date", nullable: true),
                    ManualReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ManualBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ManualAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VesselVisits", x => x.ShipKey);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContainerDaily_ShipKey",
                schema: "port",
                table: "ContainerDaily",
                column: "ShipKey");

            migrationBuilder.CreateIndex(
                name: "IX_ContainerDaily_WorkDate_ShipKey_Operator_JobType_CargoClass_FullEmpty_Size",
                schema: "port",
                table: "ContainerDaily",
                columns: new[] { "WorkDate", "ShipKey", "Operator", "JobType", "CargoClass", "FullEmpty", "Size" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoroDaily_ShipKey",
                schema: "port",
                table: "RoroDaily",
                column: "ShipKey");

            migrationBuilder.CreateIndex(
                name: "IX_RoroDaily_WorkDate_ShipKey_Operator_JobType_CargoClass",
                schema: "port",
                table: "RoroDaily",
                columns: new[] { "WorkDate", "ShipKey", "Operator", "JobType", "CargoClass" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SyncRuns_Status",
                schema: "port",
                table: "SyncRuns",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_VesselVisits_DefaultPeriod",
                schema: "port",
                table: "VesselVisits",
                column: "DefaultPeriod");

            migrationBuilder.CreateIndex(
                name: "IX_VesselVisits_ManualPeriod",
                schema: "port",
                table: "VesselVisits",
                column: "ManualPeriod");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContainerDaily",
                schema: "port");

            migrationBuilder.DropTable(
                name: "RoroDaily",
                schema: "port");

            migrationBuilder.DropTable(
                name: "SyncRuns",
                schema: "port");

            migrationBuilder.DropTable(
                name: "VesselVisits",
                schema: "port");
        }
    }
}
