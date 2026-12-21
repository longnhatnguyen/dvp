using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Port
{
    /// <summary>
    /// Contract v1.28 mục 20.1b: thêm cột chép thô (nullable) cho QUAYJOB, CNTR_DETAILS, RORO_CARGO_DETAILS; 5 bảng danh mục
    /// <c>tos.VESSELS</c>, <c>RORO_BLOCK</c>, <c>RORO_MNF_LD</c>, <c>CARGO_TYPE</c>, <c>EQUIPMENTS</c>. Ghi dấu chép lại cho QUAYJOB và
    /// CNTR_DETAILS như <see cref="OpsDhktV119"/>: lần đồng bộ thành công kế tiếp chép lại cả lịch sử của chúng một lần.
    /// RORO_CARGO_DETAILS và bảng mới là danh mục: tự ghi ở lần đồng bộ kế tiếp.
    /// </summary>
    /// <remarks>
    /// Chỉ ghi dấu khi đã có bản chép (<c>@copiedThrough</c>); NOT EXISTS nên chạy lại không trùng. Tên dấu chép cứng, không đọc hằng.
    /// </remarks>
    public partial class TosRawMoreV128 : Migration
    {
        /// <summary>SQL ghi dấu chép lại, public để test chạy lại đúng câu của migration trên DB đã đồng bộ.</summary>
        public const string RecopyMarksSql = """
            INSERT INTO tos.SyncWatermark (TableName, UpdateTime)
            SELECT m.TableName, c.UpdateTime
            FROM (VALUES (N'@recopy:QUAYJOB'), (N'@recopy:CNTR_DETAILS')) AS m (TableName)
            CROSS JOIN tos.SyncWatermark AS c
            WHERE c.TableName = N'@copiedThrough'
              AND NOT EXISTS (SELECT 1 FROM tos.SyncWatermark AS w WHERE w.TableName = m.TableName);
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CMStatus",
                schema: "tos",
                table: "RORO_CARGO_DETAILS",
                type: "nvarchar(1)",
                maxLength: 1,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "cBlock",
                schema: "tos",
                table: "RORO_CARGO_DETAILS",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "CARGO_TYPE",
                schema: "tos",
                table: "QUAYJOB",
                type: "nvarchar(2)",
                maxLength: 2,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "CntrNo",
                schema: "tos",
                table: "QUAYJOB",
                type: "nvarchar(11)",
                maxLength: 11,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "DMethod_OUT_CD",
                schema: "tos",
                table: "QUAYJOB",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "cMaLoaiPT1",
                schema: "tos",
                table: "QUAYJOB",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "CJMode_CD",
                schema: "tos",
                table: "CNTR_DETAILS",
                type: "nvarchar(4)",
                maxLength: 4,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "CMStatus",
                schema: "tos",
                table: "CNTR_DETAILS",
                type: "nvarchar(1)",
                maxLength: 1,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "LocalSZPT",
                schema: "tos",
                table: "CNTR_DETAILS",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true,
                collation: "SQL_Latin1_General_CP1_CI_AS");

            migrationBuilder.CreateTable(
                name: "CARGO_TYPE",
                schema: "tos",
                columns: table => new
                {
                    rowguid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    Description = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    update_time = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CARGO_TYPE", x => x.rowguid);
                });

            migrationBuilder.CreateTable(
                name: "EQUIPMENTS",
                schema: "tos",
                columns: table => new
                {
                    rowguid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EQU_NO = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    EQU_TYPE1 = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    MKR_NAME = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    update_time = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EQUIPMENTS", x => x.rowguid);
                });

            migrationBuilder.CreateTable(
                name: "RORO_BLOCK",
                schema: "tos",
                columns: table => new
                {
                    rowguid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BLOCK = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    MXBAY = table.Column<int>(type: "int", nullable: true),
                    MXROW = table.Column<int>(type: "int", nullable: true),
                    update_time = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RORO_BLOCK", x => x.rowguid);
                });

            migrationBuilder.CreateTable(
                name: "RORO_MNF_LD",
                schema: "tos",
                columns: table => new
                {
                    rowguid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShipKey = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    CargoClass = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: false, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    Manufacturer = table.Column<string>(type: "nvarchar(2019)", maxLength: 2019, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    VINNo = table.Column<string>(type: "nvarchar(2019)", maxLength: 2019, nullable: false, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    update_time = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RORO_MNF_LD", x => x.rowguid);
                });

            migrationBuilder.CreateTable(
                name: "VESSELS",
                schema: "tos",
                columns: table => new
                {
                    rowguid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShipID = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    ShipName = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    VESSEL_TYPE = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: true, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    IsROROVessel = table.Column<bool>(type: "bit", nullable: false),
                    update_time = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VESSELS", x => x.rowguid);
                });

            migrationBuilder.Sql(RecopyMarksSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM tos.SyncWatermark WHERE TableName IN (N'@recopy:QUAYJOB', N'@recopy:CNTR_DETAILS');");

            migrationBuilder.DropTable(
                name: "CARGO_TYPE",
                schema: "tos");

            migrationBuilder.DropTable(
                name: "EQUIPMENTS",
                schema: "tos");

            migrationBuilder.DropTable(
                name: "RORO_BLOCK",
                schema: "tos");

            migrationBuilder.DropTable(
                name: "RORO_MNF_LD",
                schema: "tos");

            migrationBuilder.DropTable(
                name: "VESSELS",
                schema: "tos");

            migrationBuilder.DropColumn(
                name: "CMStatus",
                schema: "tos",
                table: "RORO_CARGO_DETAILS");

            migrationBuilder.DropColumn(
                name: "cBlock",
                schema: "tos",
                table: "RORO_CARGO_DETAILS");

            migrationBuilder.DropColumn(
                name: "CARGO_TYPE",
                schema: "tos",
                table: "QUAYJOB");

            migrationBuilder.DropColumn(
                name: "CntrNo",
                schema: "tos",
                table: "QUAYJOB");

            migrationBuilder.DropColumn(
                name: "DMethod_OUT_CD",
                schema: "tos",
                table: "QUAYJOB");

            migrationBuilder.DropColumn(
                name: "cMaLoaiPT1",
                schema: "tos",
                table: "QUAYJOB");

            migrationBuilder.DropColumn(
                name: "CJMode_CD",
                schema: "tos",
                table: "CNTR_DETAILS");

            migrationBuilder.DropColumn(
                name: "CMStatus",
                schema: "tos",
                table: "CNTR_DETAILS");

            migrationBuilder.DropColumn(
                name: "LocalSZPT",
                schema: "tos",
                table: "CNTR_DETAILS");
        }
    }
}
