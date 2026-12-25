using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ImobiManager.Api.Data.Migrations
{
    /// <summary>#39: CPF/CNPJ único por pessoa (ignora nulos — pessoa sem documento continua permitida).</summary>
    public partial class PessoaCpfCnpjUnique : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                DECLARE duplicados integer;
                BEGIN
                    SELECT count(*) INTO duplicados
                    FROM (
                        SELECT 1
                        FROM pessoas
                        WHERE "CpfCnpj" IS NOT NULL
                        GROUP BY "CpfCnpj"
                        HAVING count(*) > 1
                    ) d;
                    IF duplicados > 0 THEN
                        RAISE EXCEPTION 'Cannot create unique CPF/CNPJ index: % duplicate value group(s) in pessoas', duplicados;
                    END IF;
                END $$;
                """);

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
