using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ImobiManager.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class ImovelProprietarioContratosLock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // An owner change must never land on a property that already has a contract: the
            // fiscal reports would rewrite history. The app-level check races with contract
            // creation under READ COMMITTED, so serialize both paths in the DB.
            migrationBuilder.Sql("""
                CREATE FUNCTION imoveis_proprietario_sem_contratos() RETURNS trigger AS $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM contratos WHERE "ImovelId" = NEW."Id") THEN
                        RAISE EXCEPTION 'Cannot change the owner of a property with contracts' USING ERRCODE = 'check_violation';
                    END IF;
                    RETURN NEW;
                END $$ LANGUAGE plpgsql;

                -- Fires only when "ProprietarioId" actually changes.
                CREATE TRIGGER trg_imoveis_proprietario_sem_contratos
                    BEFORE UPDATE OF "ProprietarioId" ON imoveis
                    FOR EACH ROW
                    WHEN (OLD."ProprietarioId" IS DISTINCT FROM NEW."ProprietarioId")
                    EXECUTE FUNCTION imoveis_proprietario_sem_contratos();

                -- Lock the property row FOR UPDATE on every contract insert: it conflicts with the
                -- owner-change UPDATE (NO KEY UPDATE), so the change waits and the trigger above
                -- then observes the committed contract.
                CREATE FUNCTION contratos_trava_imovel() RETURNS trigger AS $$
                BEGIN
                    PERFORM 1 FROM imoveis WHERE "Id" = NEW."ImovelId" FOR UPDATE;
                    RETURN NEW;
                END $$ LANGUAGE plpgsql;

                CREATE TRIGGER trg_contratos_trava_imovel
                    BEFORE INSERT ON contratos
                    FOR EACH ROW EXECUTE FUNCTION contratos_trava_imovel();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS trg_contratos_trava_imovel ON contratos;
                DROP FUNCTION IF EXISTS contratos_trava_imovel();
                DROP TRIGGER IF EXISTS trg_imoveis_proprietario_sem_contratos ON imoveis;
                DROP FUNCTION IF EXISTS imoveis_proprietario_sem_contratos();
                """);
        }
    }
}
