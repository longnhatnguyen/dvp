using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Port
{
    /// <inheritdoc />
    public partial class DropMockAddTosFacts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Berths",
                schema: "port");

            migrationBuilder.DropTable(
                name: "CraneShifts",
                schema: "port");

            migrationBuilder.DropTable(
                name: "Equipment",
                schema: "port");

            migrationBuilder.DropTable(
                name: "FinanceLines",
                schema: "port");

            migrationBuilder.DropTable(
                name: "GateDays",
                schema: "port");

            migrationBuilder.DropTable(
                name: "Plans",
                schema: "port");

            migrationBuilder.DropTable(
                name: "VesselCalls",
                schema: "port");

            migrationBuilder.DropTable(
                name: "Workforce",
                schema: "port");

            migrationBuilder.DropTable(
                name: "YardDays",
                schema: "port");

            migrationBuilder.AddColumn<int>(
                name: "DwellRows",
                schema: "port",
                table: "SyncRuns",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "GateRows",
                schema: "port",
                table: "SyncRuns",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RevenueRows",
                schema: "port",
                table: "SyncRuns",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "StaffRows",
                schema: "port",
                table: "SyncRuns",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "DwellDaily",
                schema: "port",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    Containers = table.Column<int>(type: "int", nullable: false),
                    Days = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DwellDaily", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GateDaily",
                schema: "port",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    Trucks = table.Column<int>(type: "int", nullable: false),
                    Minutes = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GateDaily", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RevenueDaily",
                schema: "port",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    Invoices = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RevenueDaily", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StaffMonthly",
                schema: "port",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    Headcount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffMonthly", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DwellDaily_Day",
                schema: "port",
                table: "DwellDaily",
                column: "Day",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GateDaily_Day",
                schema: "port",
                table: "GateDaily",
                column: "Day",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RevenueDaily_Day",
                schema: "port",
                table: "RevenueDaily",
                column: "Day",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StaffMonthly_Month",
                schema: "port",
                table: "StaffMonthly",
                column: "Month",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DwellDaily",
                schema: "port");

            migrationBuilder.DropTable(
                name: "GateDaily",
                schema: "port");

            migrationBuilder.DropTable(
                name: "RevenueDaily",
                schema: "port");

            migrationBuilder.DropTable(
                name: "StaffMonthly",
                schema: "port");

            migrationBuilder.DropColumn(
                name: "DwellRows",
                schema: "port",
                table: "SyncRuns");

            migrationBuilder.DropColumn(
                name: "GateRows",
                schema: "port",
                table: "SyncRuns");

            migrationBuilder.DropColumn(
                name: "RevenueRows",
                schema: "port",
                table: "SyncRuns");

            migrationBuilder.DropColumn(
                name: "StaffRows",
                schema: "port",
                table: "SyncRuns");

            migrationBuilder.CreateTable(
                name: "Berths",
                schema: "port",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Berths", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CraneShifts",
                schema: "port",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    Crane = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Hours = table.Column<double>(type: "float", nullable: false),
                    Moves = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CraneShifts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Equipment",
                schema: "port",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    AvailabilityPct = table.Column<double>(type: "float", nullable: false),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Units = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Equipment", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FinanceLines",
                schema: "port",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    Amount = table.Column<double>(type: "float", nullable: false),
                    Item = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Month = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinanceLines", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GateDays",
                schema: "port",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    DwellDays = table.Column<double>(type: "float", nullable: false),
                    Trucks = table.Column<int>(type: "int", nullable: false),
                    TurnaroundMinutes = table.Column<double>(type: "float", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GateDays", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Plans",
                schema: "port",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    Cost = table.Column<double>(type: "float", nullable: false),
                    Headcount = table.Column<double>(type: "float", nullable: false),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    OvertimeHours = table.Column<double>(type: "float", nullable: false),
                    Payroll = table.Column<double>(type: "float", nullable: false),
                    Revenue = table.Column<double>(type: "float", nullable: false),
                    Teu = table.Column<double>(type: "float", nullable: false),
                    VesselCalls = table.Column<double>(type: "float", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Plans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VesselCalls",
                schema: "port",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    Berth = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    BerthHours = table.Column<double>(type: "float", nullable: false),
                    Boxes20 = table.Column<int>(type: "int", nullable: false),
                    Boxes40 = table.Column<int>(type: "int", nullable: false),
                    Cranes = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    DomesticTeu = table.Column<double>(type: "float", nullable: false),
                    EmptyTeu = table.Column<double>(type: "float", nullable: false),
                    ExportTeu = table.Column<double>(type: "float", nullable: false),
                    ImportTeu = table.Column<double>(type: "float", nullable: false),
                    Line = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Moves = table.Column<int>(type: "int", nullable: false),
                    OtherHours = table.Column<double>(type: "float", nullable: false),
                    WaitHours = table.Column<double>(type: "float", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VesselCalls", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Workforce",
                schema: "port",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    Allowance = table.Column<double>(type: "float", nullable: false),
                    BasicPay = table.Column<double>(type: "float", nullable: false),
                    Department = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DepartmentCode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Headcount = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    OutputPay = table.Column<double>(type: "float", nullable: false),
                    OvertimeHours = table.Column<double>(type: "float", nullable: false),
                    OvertimePay = table.Column<double>(type: "float", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Workforce", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "YardDays",
                schema: "port",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    Block = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CapacityTeu = table.Column<double>(type: "float", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    UsedTeu = table.Column<double>(type: "float", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YardDays", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Berths_Name",
                schema: "port",
                table: "Berths",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CraneShifts_Date",
                schema: "port",
                table: "CraneShifts",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_Equipment_Month_Type",
                schema: "port",
                table: "Equipment",
                columns: new[] { "Month", "Type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinanceLines_Month_Kind_Item",
                schema: "port",
                table: "FinanceLines",
                columns: new[] { "Month", "Kind", "Item" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GateDays_Date",
                schema: "port",
                table: "GateDays",
                column: "Date",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Plans_Month",
                schema: "port",
                table: "Plans",
                column: "Month",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VesselCalls_Date",
                schema: "port",
                table: "VesselCalls",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_Workforce_DepartmentCode_Month",
                schema: "port",
                table: "Workforce",
                columns: new[] { "DepartmentCode", "Month" });

            migrationBuilder.CreateIndex(
                name: "IX_Workforce_Month_DepartmentCode",
                schema: "port",
                table: "Workforce",
                columns: new[] { "Month", "DepartmentCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_YardDays_Date_Block",
                schema: "port",
                table: "YardDays",
                columns: new[] { "Date", "Block" },
                unique: true);
        }
    }
}
