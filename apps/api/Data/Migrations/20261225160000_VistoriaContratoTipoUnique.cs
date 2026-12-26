using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ImobiManager.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class VistoriaContratoTipoUnique : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                DECLARE duplicados text;
                BEGIN
                    SELECT string_agg(format('%s/%s (%sx)', "ContratoId", "Tipo", total), ', ' ORDER BY "ContratoId", "Tipo")
                    INTO duplicados
                    FROM (
                        SELECT "ContratoId", "Tipo", count(*) AS total
                        FROM vistorias
                        GROUP BY "ContratoId", "Tipo"
                        HAVING count(*) > 1
                    ) d;
                    IF duplicados IS NOT NULL THEN
                        RAISE EXCEPTION 'Cannot create unique vistoria index: duplicate rows in vistorias: %', duplicados;
                    END IF;
                END $$;
                """);

            migrationBuilder.DropIndex(
                name: "IX_vistorias_ContratoId_Tipo",
                table: "vistorias");

            migrationBuilder.CreateIndex(
                name: "IX_vistorias_ContratoId_Tipo",
                table: "vistorias",
                columns: new[] { "ContratoId", "Tipo" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_vistorias_ContratoId_Tipo",
                table: "vistorias");

            migrationBuilder.CreateIndex(
                name: "IX_vistorias_ContratoId_Tipo",
                table: "vistorias",
                columns: new[] { "ContratoId", "Tipo" });
        }
    }
}
