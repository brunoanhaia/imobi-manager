using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ImobiManager.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class UsuarioTokenVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TokenVersion",
                table: "usuarios",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TokenVersion",
                table: "usuarios");
        }
    }
}
