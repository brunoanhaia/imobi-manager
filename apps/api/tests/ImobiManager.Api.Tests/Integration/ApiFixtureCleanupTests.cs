using Npgsql;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// Regression tests for test-database cleanup: a disposed fixture must drop the database it
/// created, and the cleanup helper must never drop a database the fixture did not create.
/// </summary>
public class ApiFixtureCleanupTests
{
    [Fact]
    public async Task DisposeAsync_DropsTheFixtureDatabase()
    {
        var fixture = new ApiFixture();
        try
        {
            // Booting the host is what creates, migrates and seeds the temporary database.
            (await fixture.Client().GetAsync("/health")).EnsureSuccessStatusCode();
            Assert.True(await ApiFixture.DatabaseExistsAsync(fixture.TestConnection));
        }
        finally
        {
            await fixture.DisposeAsync();
        }

        Assert.False(await ApiFixture.DatabaseExistsAsync(fixture.TestConnection));
    }

    [Fact]
    public async Task DropDatabaseAsync_IgnoresDatabasesNotCreatedByTheFixture()
    {
        var manual = "imobi_test_manual_" + Guid.NewGuid().ToString("N")[..8];
        await using var admin = new NpgsqlConnection(
            new NpgsqlConnectionStringBuilder(ApiFixture.BaseConnectionString) { Database = "postgres" }
                .ConnectionString);
        await admin.OpenAsync();
        await using (var create = new NpgsqlCommand($"CREATE DATABASE \"{manual}\"", admin))
            await create.ExecuteNonQueryAsync();

        try
        {
            var connectionString = new NpgsqlConnectionStringBuilder(ApiFixture.BaseConnectionString)
            {
                Database = manual
            }.ConnectionString;

            await ApiFixture.DropDatabaseAsync(connectionString);

            Assert.True(await ApiFixture.DatabaseExistsAsync(connectionString));
        }
        finally
        {
            await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{manual}\" WITH (FORCE)", admin);
            await drop.ExecuteNonQueryAsync();
        }
    }
}
