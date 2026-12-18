using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Port
{
    /// <inheritdoc />
    public partial class AddTosRawCopy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "tos");

            migrationBuilder.CreateTable(
                name: "CNTR_DETAILS",
                schema: "tos",
                columns: table => new
                {
                    ID = table.Column<decimal>(type: "numeric(18,0)", nullable: false),
                    DateIn = table.Column<DateTime>(type: "datetime", nullable: true),
                    DateOut = table.Column<DateTime>(type: "datetime", nullable: true),
                    update_time = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CNTR_DETAILS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "GATE_MONITOR",
                schema: "tos",
                columns: table => new
                {
                    rowguid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TimeIn = table.Column<DateTime>(type: "datetime", nullable: true),
                    TimeOut = table.Column<DateTime>(type: "datetime", nullable: true),
                    update_time = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GATE_MONITOR", x => x.rowguid);
                });

            migrationBuilder.CreateTable(
                name: "QUAYJOB",
                schema: "tos",
                columns: table => new
                {
                    ID = table.Column<decimal>(type: "numeric(18,0)", nullable: false),
                    Fdate = table.Column<DateTime>(type: "datetime", nullable: true),
                    ShipKey = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    OprID = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    Job_Type_RF = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    CntrClass = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: false, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    Status = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    ISO_SZTP = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    Job_Status = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    update_time = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QUAYJOB", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "RORO_CARGO_DETAILS",
                schema: "tos",
                columns: table => new
                {
                    rowguid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShipKey = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    OprID = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    CargoClass = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: false, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    Weight = table.Column<decimal>(type: "decimal(18,8)", precision: 18, scale: 8, nullable: false),
                    update_time = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RORO_CARGO_DETAILS", x => x.rowguid);
                });

            migrationBuilder.CreateTable(
                name: "RORO_QUAYJOB",
                schema: "tos",
                columns: table => new
                {
                    rowguid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Fdate = table.Column<DateTime>(type: "datetime", nullable: true),
                    MASTER_ROWGUID = table.Column<string>(type: "char(36)", nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    Job_Type_RF = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    Job_Status = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    update_time = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RORO_QUAYJOB", x => x.rowguid);
                });

            migrationBuilder.CreateTable(
                name: "SyncWatermark",
                schema: "tos",
                columns: table => new
                {
                    TableName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    UpdateTime = table.Column<DateTime>(type: "datetime", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SyncWatermark", x => x.TableName);
                });

            migrationBuilder.CreateTable(
                name: "VESSEL_SCHEDULE",
                schema: "tos",
                columns: table => new
                {
                    ShipKey = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    ShipID = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    ShipYear = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    ShipVoy = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    Opr_CD = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    BERTH_NO = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    ATA = table.Column<DateTime>(type: "datetime", nullable: true),
                    BerthDate = table.Column<DateTime>(type: "datetime", nullable: true),
                    ATD = table.Column<DateTime>(type: "datetime", nullable: true),
                    update_time = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VESSEL_SCHEDULE", x => x.ShipKey);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CNTR_DETAILS_DateOut",
                schema: "tos",
                table: "CNTR_DETAILS",
                column: "DateOut");

            migrationBuilder.CreateIndex(
                name: "IX_GATE_MONITOR_TimeIn",
                schema: "tos",
                table: "GATE_MONITOR",
                column: "TimeIn");

            migrationBuilder.CreateIndex(
                name: "IX_QUAYJOB_Fdate",
                schema: "tos",
                table: "QUAYJOB",
                column: "Fdate");

            migrationBuilder.CreateIndex(
                name: "IX_QUAYJOB_ShipKey_Fdate",
                schema: "tos",
                table: "QUAYJOB",
                columns: new[] { "ShipKey", "Fdate" })
                .Annotation("SqlServer:Include", new[] { "Job_Status" });

            migrationBuilder.CreateIndex(
                name: "IX_RORO_CARGO_DETAILS_ShipKey",
                schema: "tos",
                table: "RORO_CARGO_DETAILS",
                column: "ShipKey");

            migrationBuilder.CreateIndex(
                name: "IX_RORO_QUAYJOB_Fdate",
                schema: "tos",
                table: "RORO_QUAYJOB",
                column: "Fdate");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CNTR_DETAILS",
                schema: "tos");

            migrationBuilder.DropTable(
                name: "GATE_MONITOR",
                schema: "tos");

            migrationBuilder.DropTable(
                name: "QUAYJOB",
                schema: "tos");

            migrationBuilder.DropTable(
                name: "RORO_CARGO_DETAILS",
                schema: "tos");

            migrationBuilder.DropTable(
                name: "RORO_QUAYJOB",
                schema: "tos");

            migrationBuilder.DropTable(
                name: "SyncWatermark",
                schema: "tos");

            migrationBuilder.DropTable(
                name: "VESSEL_SCHEDULE",
                schema: "tos");
        }
    }
}
