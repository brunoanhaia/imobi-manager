using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ImobiManager.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Venda_FinalidadeEValor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Finalidade",
                table: "imoveis",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "ValorVenda",
                table: "imoveis",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Finalidade",
                table: "imoveis");

            migrationBuilder.DropColumn(
                name: "ValorVenda",
                table: "imoveis");
        }
    }
}
