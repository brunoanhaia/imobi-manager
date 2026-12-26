using Npgsql;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// Codacy High — an owner change must not race with contract creation: the DB serializes both
/// paths so a contract never ends up owned by an old proprietário.
/// </summary>
public class ImovelProprietarioConcurrencyTests : IClassFixture<ApiFixture>
{
    private const string InsertContratoSql = """
        INSERT INTO contratos ("Numero", "ImovelId", "DataInicio", "DataFim", "DiaVencimento",
            "ValorAluguel", "ValorCondominio", "ValorIptu", "TaxaAdministracaoPercentual",
            "Garantia", "IndiceReajuste", "MultaRescisoriaAluguais", "ClausulasTexto",
            "Status", "CriadoEm")
        SELECT @numero, @imovelId, "DataInicio", "DataFim", "DiaVencimento",
            "ValorAluguel", "ValorCondominio", "ValorIptu", "TaxaAdministracaoPercentual",
            "Garantia", "IndiceReajuste", "MultaRescisoriaAluguais", "ClausulasTexto",
            "Status", now()
        FROM contratos ORDER BY "Id" LIMIT 1
        RETURNING "Id"
        """;

    private const string UpdateProprietarioSql = """
        UPDATE imoveis SET "ProprietarioId" = @proprietarioId WHERE "Id" = @imovelId
        """;

    private readonly ApiFixture _api;

    public ImovelProprietarioConcurrencyTests(ApiFixture api) => _api = api;

    [Fact]
    public async Task ContractInsertAndOwnerChange_SerializeOnImovelRow()
    {
        await _api.TokenAdminAsync(); // boots the host, creates/migrates/seeds the test database

        await using var setup = await OpenAsync();
        var imovelId = Convert.ToInt32(await ScalarAsync(setup, """
            SELECT i."Id" FROM imoveis i
            WHERE NOT EXISTS (SELECT 1 FROM contratos c WHERE c."ImovelId" = i."Id")
            ORDER BY i."Id" LIMIT 1
            """) ?? throw new InvalidOperationException("Seed has no property without contracts."));
        var proprietarioAtual = Convert.ToInt32(await ScalarAsync(setup,
            """SELECT "ProprietarioId" FROM imoveis WHERE "Id" = @imovelId""", ("imovelId", imovelId)));
        var outroProprietario = Convert.ToInt32(await ScalarAsync(setup,
            """SELECT "Id" FROM pessoas WHERE "Id" <> @atual ORDER BY "Id" LIMIT 1""", ("atual", proprietarioAtual)));

        try
        {
            // Ordering 1: the contract insert holds the property row lock; the owner change waits
            // and then fails because the committed contract is there.
            await using (var conn1 = await OpenAsync())
            await using (var conn2 = await OpenAsync())
            await using (var tx1 = await conn1.BeginTransactionAsync())
            await using (var tx2 = await conn2.BeginTransactionAsync())
            {
                var contratoId = Convert.ToInt32(await ScalarAsync(conn1, tx1, InsertContratoSql,
                    ("numero", "T-" + Guid.NewGuid().ToString("N")[..16]), ("imovelId", imovelId)));

                var update = ExecuteAsync(conn2, tx2, UpdateProprietarioSql,
                    ("proprietarioId", outroProprietario), ("imovelId", imovelId));
                await WaitForLockAsync(setup, "UPDATE imoveis", update);
                await tx1.CommitAsync();

                var error = await Assert.ThrowsAsync<PostgresException>(() => update);
                Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
                await tx2.RollbackAsync();

                Assert.Equal(proprietarioAtual, Convert.ToInt32(await ScalarAsync(setup,
                    """SELECT "ProprietarioId" FROM imoveis WHERE "Id" = @imovelId""", ("imovelId", imovelId))));
                await ExecuteAsync(setup, null, """DELETE FROM contratos WHERE "Id" = @contratoId""",
                    ("contratoId", contratoId));
            }

            // Ordering 2: the owner change holds the row lock; the contract insert waits and then
            // commits against the new owner.
            await using (var conn1 = await OpenAsync())
            await using (var conn2 = await OpenAsync())
            await using (var tx1 = await conn1.BeginTransactionAsync())
            await using (var tx2 = await conn2.BeginTransactionAsync())
            {
                await ExecuteAsync(conn1, tx1, UpdateProprietarioSql,
                    ("proprietarioId", outroProprietario), ("imovelId", imovelId));

                var insert = ScalarAsync(conn2, tx2, InsertContratoSql,
                    ("numero", "T-" + Guid.NewGuid().ToString("N")[..16]), ("imovelId", imovelId));
                await WaitForLockAsync(setup, "INSERT INTO contratos", insert);
                await tx1.CommitAsync();
                var contratoId = Convert.ToInt32(await insert);
                await tx2.CommitAsync();

                Assert.Equal(outroProprietario, Convert.ToInt32(await ScalarAsync(setup,
                    """SELECT "ProprietarioId" FROM imoveis WHERE "Id" = @imovelId""", ("imovelId", imovelId))));
                await ExecuteAsync(setup, null, """DELETE FROM contratos WHERE "Id" = @contratoId""",
                    ("contratoId", contratoId));
            }
        }
        finally
        {
            await ExecuteAsync(setup, null, """DELETE FROM contratos WHERE "ImovelId" = @imovelId""",
                ("imovelId", imovelId));
            await ExecuteAsync(setup, null, UpdateProprietarioSql,
                ("proprietarioId", proprietarioAtual), ("imovelId", imovelId));
        }
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var conn = new NpgsqlConnection(_api.TestConnection);
        await conn.OpenAsync();
        return conn;
    }

    private static async Task<object?> ScalarAsync(
        NpgsqlConnection conn, string sql, params (string Name, object Value)[] args) =>
        await ScalarAsync(conn, null, sql, args);

    private static async Task<object?> ScalarAsync(
        NpgsqlConnection conn, NpgsqlTransaction? tx, string sql, params (string Name, object Value)[] args)
    {
        await using var cmd = new NpgsqlCommand(sql, conn, tx);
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

    private static async Task WaitForLockAsync(NpgsqlConnection observer, string queryFragment, Task blocked)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            if (blocked.IsCompleted)
            {
                await blocked;
                throw new InvalidOperationException(
                    $"Expected query '{queryFragment}' to wait on the property row lock.");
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
        throw new TimeoutException($"Query '{queryFragment}' did not wait on the property row lock.");
    }
}
