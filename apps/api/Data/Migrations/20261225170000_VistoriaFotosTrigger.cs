using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ImobiManager.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class VistoriaFotosTrigger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Photos are immutable once the vistoria is realized; enforce it in the DB so an
            // upload racing with RealizarAsync cannot slip in after the app-level check.
            migrationBuilder.Sql("""
                CREATE FUNCTION vistoria_fotos_somente_agendada() RETURNS trigger AS $$
                DECLARE
                    status_atual integer;
                BEGIN
                    -- Lock the vistoria row so a concurrent RealizarAsync commits first and is
                    -- observed here before the photo insert commits; otherwise READ COMMITTED
                    -- could let both transactions pass and leave photos on a realized vistoria.
                    SELECT "Status" INTO status_atual
                    FROM vistorias
                    WHERE "Id" = NEW."VistoriaId"
                    FOR UPDATE;

                    IF status_atual = 2 THEN
                        RAISE EXCEPTION 'Cannot attach photos to a realized vistoria' USING ERRCODE = 'check_violation';
                    END IF;
                    RETURN NEW;
                END $$ LANGUAGE plpgsql;

                CREATE TRIGGER trg_vistoria_fotos_somente_agendada
                    BEFORE INSERT ON vistoria_fotos
                    FOR EACH ROW EXECUTE FUNCTION vistoria_fotos_somente_agendada();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS trg_vistoria_fotos_somente_agendada ON vistoria_fotos;
                DROP FUNCTION IF EXISTS vistoria_fotos_somente_agendada();
                """);
        }
    }
}
