using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Port
{
    /// <inheritdoc />
    public partial class VesselPlanV119 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "DIS_QTY",
                schema: "tos",
                table: "VESSEL_SCHEDULE",
                type: "numeric(10,0)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ETC",
                schema: "tos",
                table: "VESSEL_SCHEDULE",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LOAD_QTY",
                schema: "tos",
                table: "VESSEL_SCHEDULE",
                type: "numeric(10,0)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DIS_QTY",
                schema: "tos",
                table: "VESSEL_SCHEDULE");

            migrationBuilder.DropColumn(
                name: "ETC",
                schema: "tos",
                table: "VESSEL_SCHEDULE");

            migrationBuilder.DropColumn(
                name: "LOAD_QTY",
                schema: "tos",
                table: "VESSEL_SCHEDULE");
        }
    }
}
