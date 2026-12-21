using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Port
{
    /// <inheritdoc />
    public partial class QuayJobCoveringIndexV119 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_QUAYJOB_Fdate",
                schema: "tos",
                table: "QUAYJOB");

            migrationBuilder.DropIndex(
                name: "IX_QUAYJOB_ShipKey_Fdate",
                schema: "tos",
                table: "QUAYJOB");

            migrationBuilder.CreateIndex(
                name: "IX_QUAYJOB_Fdate",
                schema: "tos",
                table: "QUAYJOB",
                column: "Fdate")
                .Annotation("SqlServer:Include", new[] { "ShipKey", "Job_Type_RF", "Job_Status", "DMethod_CD" });

            migrationBuilder.CreateIndex(
                name: "IX_QUAYJOB_ShipKey_Fdate",
                schema: "tos",
                table: "QUAYJOB",
                columns: new[] { "ShipKey", "Fdate" })
                .Annotation("SqlServer:Include", new[] { "Job_Status", "Job_Type_RF" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_QUAYJOB_Fdate",
                schema: "tos",
                table: "QUAYJOB");

            migrationBuilder.DropIndex(
                name: "IX_QUAYJOB_ShipKey_Fdate",
                schema: "tos",
                table: "QUAYJOB");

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
        }
    }
}
