using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ImobiManager.Api.Data.Migrations
{
    /// <summary>#39: CPF/CNPJ único por pessoa (ignora nulos — pessoa sem documento continua permitida).</summary>
    public partial class PessoaCpfCnpjUnique : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_pessoas_CpfCnpj", table: "pessoas");
            migrationBuilder.CreateIndex(
                name: "IX_pessoas_CpfCnpj",
                table: "pessoas",
                column: "CpfCnpj",
                unique: true,
                filter: "\"CpfCnpj\" IS NOT NULL");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_pessoas_CpfCnpj", table: "pessoas");
            migrationBuilder.CreateIndex(name: "IX_pessoas_CpfCnpj", table: "pessoas", column: "CpfCnpj");
        }
    }
}
