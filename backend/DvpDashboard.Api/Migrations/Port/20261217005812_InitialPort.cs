using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Port
{
    /// <inheritdoc />
    public partial class InitialPort : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Berths",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Berths", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CraneShifts",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Crane = table.Column<string>(type: "TEXT", nullable: false),
                    Moves = table.Column<int>(type: "INTEGER", nullable: false),
                    Hours = table.Column<double>(type: "REAL", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CraneShifts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Departments",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Departments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Equipment",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Month = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Type = table.Column<string>(type: "TEXT", nullable: false),
                    Units = table.Column<int>(type: "INTEGER", nullable: false),
                    AvailabilityPct = table.Column<double>(type: "REAL", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Equipment", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FinanceLines",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Month = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Kind = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Item = table.Column<string>(type: "TEXT", nullable: false),
                    Amount = table.Column<double>(type: "REAL", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinanceLines", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GateDays",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Trucks = table.Column<int>(type: "INTEGER", nullable: false),
                    TurnaroundMinutes = table.Column<double>(type: "REAL", nullable: false),
                    DwellDays = table.Column<double>(type: "REAL", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GateDays", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Plans",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Month = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Teu = table.Column<double>(type: "REAL", nullable: false),
                    VesselCalls = table.Column<double>(type: "REAL", nullable: false),
                    Revenue = table.Column<double>(type: "REAL", nullable: false),
                    Cost = table.Column<double>(type: "REAL", nullable: false),
                    Payroll = table.Column<double>(type: "REAL", nullable: false),
                    Headcount = table.Column<double>(type: "REAL", nullable: false),
                    OvertimeHours = table.Column<double>(type: "REAL", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Plans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VesselCalls",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Line = table.Column<string>(type: "TEXT", nullable: false),
                    Berth = table.Column<string>(type: "TEXT", nullable: false),
                    Cranes = table.Column<int>(type: "INTEGER", nullable: false),
                    Boxes20 = table.Column<int>(type: "INTEGER", nullable: false),
                    Boxes40 = table.Column<int>(type: "INTEGER", nullable: false),
                    Moves = table.Column<int>(type: "INTEGER", nullable: false),
                    ExportTeu = table.Column<double>(type: "REAL", nullable: false),
                    ImportTeu = table.Column<double>(type: "REAL", nullable: false),
                    DomesticTeu = table.Column<double>(type: "REAL", nullable: false),
                    EmptyTeu = table.Column<double>(type: "REAL", nullable: false),
                    WaitHours = table.Column<double>(type: "REAL", nullable: false),
                    BerthHours = table.Column<double>(type: "REAL", nullable: false),
                    OtherHours = table.Column<double>(type: "REAL", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VesselCalls", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Workforce",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Month = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    DepartmentCode = table.Column<string>(type: "TEXT", nullable: false),
                    Department = table.Column<string>(type: "TEXT", nullable: false),
                    Headcount = table.Column<int>(type: "INTEGER", nullable: false),
                    BasicPay = table.Column<double>(type: "REAL", nullable: false),
                    OutputPay = table.Column<double>(type: "REAL", nullable: false),
                    OvertimePay = table.Column<double>(type: "REAL", nullable: false),
                    Allowance = table.Column<double>(type: "REAL", nullable: false),
                    OvertimeHours = table.Column<double>(type: "REAL", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Workforce", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "YardDays",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Block = table.Column<string>(type: "TEXT", nullable: false),
                    CapacityTeu = table.Column<double>(type: "REAL", nullable: false),
                    UsedTeu = table.Column<double>(type: "REAL", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YardDays", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Berths_Name",
                table: "Berths",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CraneShifts_Date",
                table: "CraneShifts",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_Departments_Code",
                table: "Departments",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Equipment_Month_Type",
                table: "Equipment",
                columns: new[] { "Month", "Type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinanceLines_Month_Kind_Item",
                table: "FinanceLines",
                columns: new[] { "Month", "Kind", "Item" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GateDays_Date",
                table: "GateDays",
                column: "Date",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Plans_Month",
                table: "Plans",
                column: "Month",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VesselCalls_Date",
                table: "VesselCalls",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_Workforce_DepartmentCode_Month",
                table: "Workforce",
                columns: new[] { "DepartmentCode", "Month" });

            migrationBuilder.CreateIndex(
                name: "IX_Workforce_Month_DepartmentCode",
                table: "Workforce",
                columns: new[] { "Month", "DepartmentCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_YardDays_Date_Block",
                table: "YardDays",
                columns: new[] { "Date", "Block" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Berths");

            migrationBuilder.DropTable(
                name: "CraneShifts");

            migrationBuilder.DropTable(
                name: "Departments");

            migrationBuilder.DropTable(
                name: "Equipment");

            migrationBuilder.DropTable(
                name: "FinanceLines");

            migrationBuilder.DropTable(
                name: "GateDays");

            migrationBuilder.DropTable(
                name: "Plans");

            migrationBuilder.DropTable(
                name: "VesselCalls");

            migrationBuilder.DropTable(
                name: "Workforce");

            migrationBuilder.DropTable(
                name: "YardDays");
        }
    }
}
