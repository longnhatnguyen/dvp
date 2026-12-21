using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Port
{
    /// <summary>
    /// Contract v1.19 mục 20.1, 20.5: thêm cột chép thô (nullable) cho QUAYJOB, GATE_MONITOR, CNTR_DETAILS, RORO_CARGO_DETAILS; bảng
    /// <c>tos.BLOCK</c>; bảng <c>port.OpsTargets</c>. Ghi dấu chép lại (<c>@recopy:&lt;bảng&gt;</c>, xem TosRawCopy.RecopyMarkPrefix) cho
    /// 3 bảng tác nghiệp có cột mới: lần đồng bộ thành công kế tiếp chép lại cả lịch sử của chúng một lần (dòng cũ đang trống cột mới).
    /// RORO_CARGO_DETAILS là danh mục: so khác ở lần đồng bộ kế tiếp tự ghi lại mọi dòng.
    /// </summary>
    /// <remarks>
    /// Chỉ ghi dấu khi đã có bản chép (<c>@copiedThrough</c>): chưa chép lần nào thì lần đầu đã chép từ đầu. NOT EXISTS nên chạy lại không
    /// trùng. Tên dấu chép cứng (không đọc hằng trong code): đổi hằng sau này không được làm đổi migration đã chạy.
    /// </remarks>
    public partial class OpsDhktV119 : Migration
    {
        /// <summary>SQL ghi dấu chép lại, public để test chạy lại đúng câu của migration trên DB đã đồng bộ.</summary>
        public const string RecopyMarksSql = """
            INSERT INTO tos.SyncWatermark (TableName, UpdateTime)
            SELECT m.TableName, c.UpdateTime
            FROM (VALUES (N'@recopy:QUAYJOB'), (N'@recopy:GATE_MONITOR'), (N'@recopy:CNTR_DETAILS')) AS m (TableName)
            CROSS JOIN tos.SyncWatermark AS c
            WHERE c.TableName = N'@copiedThrough'
              AND NOT EXISTS (SELECT 1 FROM tos.SyncWatermark AS w WHERE w.TableName = m.TableName);
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DateIn",
                schema: "tos",
                table: "RORO_CARGO_DETAILS",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateOut",
                schema: "tos",
                table: "RORO_CARGO_DETAILS",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Manufacturer",
                schema: "tos",
                table: "RORO_CARGO_DETAILS",
                type: "nvarchar(2019)",
                maxLength: 2019,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "DMethod_CD",
                schema: "tos",
                table: "QUAYJOB",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<DateTime>(
                name: "StartDate",
                schema: "tos",
                table: "QUAYJOB",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CJMode_CD",
                schema: "tos",
                table: "GATE_MONITOR",
                type: "nvarchar(4)",
                maxLength: 4,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "CntrNo",
                schema: "tos",
                table: "GATE_MONITOR",
                type: "nvarchar(11)",
                maxLength: 11,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "EQU_NO",
                schema: "tos",
                table: "GATE_MONITOR",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "TruckNo",
                schema: "tos",
                table: "GATE_MONITOR",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "cBay",
                schema: "tos",
                table: "GATE_MONITOR",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "cBlock",
                schema: "tos",
                table: "GATE_MONITOR",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "cRow",
                schema: "tos",
                table: "GATE_MONITOR",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "cTier",
                schema: "tos",
                table: "GATE_MONITOR",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "CARGO_TYPE",
                schema: "tos",
                table: "CNTR_DETAILS",
                type: "nvarchar(2)",
                maxLength: 2,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "CntrNo",
                schema: "tos",
                table: "CNTR_DETAILS",
                type: "nvarchar(15)",
                maxLength: 15,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "ISO_SZTP",
                schema: "tos",
                table: "CNTR_DETAILS",
                type: "nvarchar(4)",
                maxLength: 4,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "OprID",
                schema: "tos",
                table: "CNTR_DETAILS",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "tos",
                table: "CNTR_DETAILS",
                type: "nvarchar(1)",
                maxLength: 1,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "cBlock",
                schema: "tos",
                table: "CNTR_DETAILS",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.CreateTable(
                name: "BLOCK",
                schema: "tos",
                columns: table => new
                {
                    rowguid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BLOCK = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    CAPACITY = table.Column<decimal>(type: "numeric(10,0)", nullable: true),
                    RFPLUG_NO = table.Column<decimal>(type: "numeric(5,0)", nullable: true),
                    IS_VIRTUAL = table.Column<bool>(type: "bit", nullable: false),
                    update_time = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BLOCK", x => x.rowguid);
                });

            migrationBuilder.CreateTable(
                name: "OpsTargets",
                schema: "port",
                columns: table => new
                {
                    Key = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<int>(type: "int", nullable: false),
                    Value = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpsTargets", x => new { x.Key, x.Year, x.Month });
                });

            migrationBuilder.CreateIndex(
                name: "IX_GATE_MONITOR_TimeOut",
                schema: "tos",
                table: "GATE_MONITOR",
                column: "TimeOut");

            migrationBuilder.Sql(RecopyMarksSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM tos.SyncWatermark WHERE TableName LIKE N'@recopy:%';");

            migrationBuilder.DropTable(
                name: "BLOCK",
                schema: "tos");

            migrationBuilder.DropTable(
                name: "OpsTargets",
                schema: "port");

            migrationBuilder.DropIndex(
                name: "IX_GATE_MONITOR_TimeOut",
                schema: "tos",
                table: "GATE_MONITOR");

            migrationBuilder.DropColumn(
                name: "DateIn",
                schema: "tos",
                table: "RORO_CARGO_DETAILS");

            migrationBuilder.DropColumn(
                name: "DateOut",
                schema: "tos",
                table: "RORO_CARGO_DETAILS");

            migrationBuilder.DropColumn(
                name: "Manufacturer",
                schema: "tos",
                table: "RORO_CARGO_DETAILS");

            migrationBuilder.DropColumn(
                name: "DMethod_CD",
                schema: "tos",
                table: "QUAYJOB");

            migrationBuilder.DropColumn(
                name: "StartDate",
                schema: "tos",
                table: "QUAYJOB");

            migrationBuilder.DropColumn(
                name: "CJMode_CD",
                schema: "tos",
                table: "GATE_MONITOR");

            migrationBuilder.DropColumn(
                name: "CntrNo",
                schema: "tos",
                table: "GATE_MONITOR");

            migrationBuilder.DropColumn(
                name: "EQU_NO",
                schema: "tos",
                table: "GATE_MONITOR");

            migrationBuilder.DropColumn(
                name: "TruckNo",
                schema: "tos",
                table: "GATE_MONITOR");

            migrationBuilder.DropColumn(
                name: "cBay",
                schema: "tos",
                table: "GATE_MONITOR");

            migrationBuilder.DropColumn(
                name: "cBlock",
                schema: "tos",
                table: "GATE_MONITOR");

            migrationBuilder.DropColumn(
                name: "cRow",
                schema: "tos",
                table: "GATE_MONITOR");

            migrationBuilder.DropColumn(
                name: "cTier",
                schema: "tos",
                table: "GATE_MONITOR");

            migrationBuilder.DropColumn(
                name: "CARGO_TYPE",
                schema: "tos",
                table: "CNTR_DETAILS");

            migrationBuilder.DropColumn(
                name: "CntrNo",
                schema: "tos",
                table: "CNTR_DETAILS");

            migrationBuilder.DropColumn(
                name: "ISO_SZTP",
                schema: "tos",
                table: "CNTR_DETAILS");

            migrationBuilder.DropColumn(
                name: "OprID",
                schema: "tos",
                table: "CNTR_DETAILS");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "tos",
                table: "CNTR_DETAILS");

            migrationBuilder.DropColumn(
                name: "cBlock",
                schema: "tos",
                table: "CNTR_DETAILS");
        }
    }
}
