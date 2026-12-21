using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DvpDashboard.Api.Migrations.Gate
{
    /// <inheritdoc />
    public partial class GatePassEditsV125 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PassEdits",
                schema: "gate",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PassId = table.Column<long>(type: "bigint", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    EditedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    EditedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Changes = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PassEdits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PassEdits_Passes_PassId",
                        column: x => x.PassId,
                        principalSchema: "gate",
                        principalTable: "Passes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PassEdits_PassId_EditedAt",
                schema: "gate",
                table: "PassEdits",
                columns: new[] { "PassId", "EditedAt" });

            // Lượt đã sửa trước v1.25 chỉ có lý do gần nhất: chép thành 1 dòng, Changes rỗng.
            migrationBuilder.Sql("""
                INSERT INTO gate.PassEdits (PassId, Reason, EditedBy, EditedAt, Changes)
                SELECT Id, EditReason, ISNULL(EditedBy, N''), EditedAt, N'[]'
                FROM gate.Passes WHERE EditReason IS NOT NULL AND EditedAt IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PassEdits",
                schema: "gate");
        }
    }
}
