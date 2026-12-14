using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TP04.Migrations
{
    /// <inheritdoc />
    public partial class AddPantryItemNote : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "AppPantryItems",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Note",
                table: "AppPantryItems");
        }
    }
}
