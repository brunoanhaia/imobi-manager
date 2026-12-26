using Npgsql;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

public class VistoriaFotoConcurrencyTests : IClassFixture<ApiFixture>
{
    private const string InsertFotoSql = """
        INSERT INTO vistoria_fotos ("VistoriaId", "StorageKey", "NomeArquivo", "Ordem", "CriadoEm")
        VALUES (@vistoriaId, @storageKey, 'foto.png', 1, now())
        """;

    private const string UpdateStatusSql = """
        UPDATE vistorias SET "Status" = @status, "RealizadaEm" = now()
        WHERE "Id" = @vistoriaId
        """;

    private readonly ApiFixture _api;

    public VistoriaFotoConcurrencyTests(ApiFixture api) => _api = api;

    [Fact]
    public async Task UploadAndRealizacao_SerializeOnVistoriaRow()
    {
        await _api.TokenAdminAsync(); // boots the host, creates/migrates/seeds the test database

        await using var setup = await OpenAsync();
        var contratoId = Convert.ToInt32(await ScalarAsync(setup, """
            INSERT INTO contratos ("Numero", "ImovelId", "DataInicio", "DataFim", "DiaVencimento",
                "ValorAluguel", "ValorCondominio", "ValorIptu", "TaxaAdministracaoPercentual",
                "Garantia", "IndiceReajuste", "MultaRescisoriaAluguais", "ClausulasTexto",
                "Status", "CriadoEm")
            SELECT @numero, "ImovelId", "DataInicio", "DataFim", "DiaVencimento",
                "ValorAluguel", "ValorCondominio", "ValorIptu", "TaxaAdministracaoPercentual",
                "Garantia", "IndiceReajuste", "MultaRescisoriaAluguais", "ClausulasTexto",
                "Status", now()
            FROM contratos ORDER BY "Id" LIMIT 1
            RETURNING "Id"
            """, ("numero", "T-" + Guid.NewGuid().ToString("N")[..16])));

        var vistoriaId = Convert.ToInt32(await ScalarAsync(setup, """
            INSERT INTO vistorias ("ContratoId", "Tipo", "Status", "Data", "RegistradoPorId", "CriadoEm")
            SELECT @contratoId, 1, 1, CURRENT_DATE, "Id", now()
            FROM usuarios ORDER BY "Id" LIMIT 1
            RETURNING "Id"
            """, ("contratoId", contratoId)));

        try
        {
            // Ordering 1: photo insert holds the vistoria row lock; realization waits and commits after.
            await using (var conn1 = await OpenAsync())
            await using (var conn2 = await OpenAsync())
            await using (var tx1 = await conn1.BeginTransactionAsync())
            await using (var tx2 = await conn2.BeginTransactionAsync())
            {
                await ExecuteAsync(conn1, tx1, InsertFotoSql,
                    ("vistoriaId", vistoriaId), ("storageKey", $"teste/{Guid.NewGuid():N}.png"));

                var update = ExecuteAsync(conn2, tx2, UpdateStatusSql,
                    ("status", 2), ("vistoriaId", vistoriaId));
                await WaitForLockAsync(setup, "UPDATE vistorias", update);
                await tx1.CommitAsync();
                await update;
                await tx2.CommitAsync();
            }

            Assert.Equal(2, Convert.ToInt32(await ScalarAsync(setup,
                """SELECT "Status" FROM vistorias WHERE "Id" = @vistoriaId""",
                ("vistoriaId", vistoriaId))));
            Assert.Equal(1L, await ScalarAsync(setup,
                """SELECT count(*) FROM vistoria_fotos WHERE "VistoriaId" = @vistoriaId""",
                ("vistoriaId", vistoriaId)));

            // Ordering 2: realization holds the row lock; photo insert waits, sees Status=2 and fails.
            await ExecuteAsync(setup, null,
                """DELETE FROM vistoria_fotos WHERE "VistoriaId" = @vistoriaId""",
                ("vistoriaId", vistoriaId));
            await ExecuteAsync(setup, null, UpdateStatusSql,
                ("status", 1), ("vistoriaId", vistoriaId));

            await using (var conn1 = await OpenAsync())
            await using (var conn2 = await OpenAsync())
            await using (var tx1 = await conn1.BeginTransactionAsync())
            await using (var tx2 = await conn2.BeginTransactionAsync())
            {
                await ExecuteAsync(conn1, tx1, UpdateStatusSql,
                    ("status", 2), ("vistoriaId", vistoriaId));

                var insert = ExecuteAsync(conn2, tx2, InsertFotoSql,
                    ("vistoriaId", vistoriaId), ("storageKey", $"teste/{Guid.NewGuid():N}.png"));
                await WaitForLockAsync(setup, "INSERT INTO vistoria_fotos", insert);
                await tx1.CommitAsync();

                var error = await Assert.ThrowsAsync<PostgresException>(() => insert);
                Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
                await tx2.RollbackAsync();
            }

            Assert.Equal(0L, await ScalarAsync(setup,
                """SELECT count(*) FROM vistoria_fotos WHERE "VistoriaId" = @vistoriaId""",
                ("vistoriaId", vistoriaId)));
        }
        finally
        {
            await ExecuteAsync(setup, null,
                """DELETE FROM vistoria_fotos WHERE "VistoriaId" = @vistoriaId""",
                ("vistoriaId", vistoriaId));
            await ExecuteAsync(setup, null,
                """DELETE FROM vistorias WHERE "Id" = @vistoriaId""",
                ("vistoriaId", vistoriaId));
            await ExecuteAsync(setup, null,
                """DELETE FROM contratos WHERE "Id" = @contratoId""",
                ("contratoId", contratoId));
        }
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var conn = new NpgsqlConnection(_api.TestConnection);
        await conn.OpenAsync();
        return conn;
    }

    private static async Task<object?> ScalarAsync(
        NpgsqlConnection conn, string sql, params (string Name, object Value)[] args)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value);
        return await cmd.ExecuteScalarAsync();
    }

    private static async Task ExecuteAsync(
        NpgsqlConnection conn, NpgsqlTransaction? tx, string sql,
        params (string Name, object Value)[] args)
    {
        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task WaitForLockAsync(
        NpgsqlConnection observer, string queryFragment, Task blocked)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            if (blocked.IsCompleted)
            {
                await blocked;
                throw new InvalidOperationException(
                    $"Expected query '{queryFragment}' to wait on the vistoria row lock.");
            }

            var waiting = Convert.ToInt64(await ScalarAsync(observer, """
                SELECT count(*) FROM pg_stat_activity
                WHERE datname = current_database()
                  AND state = 'active'
                  AND wait_event_type = 'Lock'
                  AND query ILIKE @pattern
                """, ("pattern", $"%{queryFragment}%")));
            if (waiting > 0) return;
            await Task.Delay(25);
        }
        throw new TimeoutException($"Query '{queryFragment}' did not wait on the vistoria row lock.");
    }
}
