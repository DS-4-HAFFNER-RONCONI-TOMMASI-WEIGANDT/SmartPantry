using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TP04.Migrations
{
    /// <inheritdoc />
    public partial class AddExternalApiCallLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppExternalApiCallLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Operation = table.Column<int>(type: "int", nullable: false),
                    Outcome = table.Column<int>(type: "int", nullable: false),
                    DurationMs = table.Column<long>(type: "bigint", nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppExternalApiCallLogs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppExternalApiCallLogs_OccurredAt",
                table: "AppExternalApiCallLogs",
                column: "OccurredAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppExternalApiCallLogs");
        }
    }
}
