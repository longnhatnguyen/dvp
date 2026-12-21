using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Gate
{
    /// <inheritdoc />
    public partial class GateEditV124 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EditReason",
                schema: "gate",
                table: "Passes",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EditedAt",
                schema: "gate",
                table: "Passes",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EditedBy",
                schema: "gate",
                table: "Passes",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EditReason",
                schema: "gate",
                table: "Passes");

            migrationBuilder.DropColumn(
                name: "EditedAt",
                schema: "gate",
                table: "Passes");

            migrationBuilder.DropColumn(
                name: "EditedBy",
                schema: "gate",
                table: "Passes");
        }
    }
}
