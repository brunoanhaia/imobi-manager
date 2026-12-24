using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// Production startup must never seed demo data and must not need CREATE DATABASE
/// privileges; the initial Admin comes only from Bootstrap__AdminEmail/Password.
/// </summary>
public class ProductionStartupTests : IAsyncLifetime
{
    private readonly string _database = "imobi_prod_test_" + Guid.NewGuid().ToString("N")[..12];

    private string ConnectionString => new NpgsqlConnectionStringBuilder(ApiFixture.BaseConnectionString)
    {
        Database = _database
    }.ConnectionString;

    // In production the database is provisioned outside the application (restricted user).
    public async Task InitializeAsync() =>
        await ExecuteOnAdminDbAsync($"CREATE DATABASE \"{_database}\"");

    public async Task DisposeAsync() =>
        await ExecuteOnAdminDbAsync($"DROP DATABASE IF EXISTS \"{_database}\" WITH (FORCE)");

    private static async Task ExecuteOnAdminDbAsync(string sql)
    {
        var admin = new NpgsqlConnectionStringBuilder(ApiFixture.BaseConnectionString) { Database = "postgres" };
        await using var conn = new NpgsqlConnection(admin.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<bool> DatabaseExistsAsync(string database)
    {
        var admin = new NpgsqlConnectionStringBuilder(ApiFixture.BaseConnectionString) { Database = "postgres" };
        await using var conn = new NpgsqlConnection(admin.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = @nome", conn);
        cmd.Parameters.AddWithValue("nome", database);
        return await cmd.ExecuteScalarAsync() is not null;
    }

    private static IHostEnvironment Environment(string name) => new FakeEnvironment(name);

    private sealed class FakeEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "ImobiManager.Api.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private ServiceProvider BuildServices(string? bootstrapPassword, string? bootstrapEmail = null, string? adminNome = null)
    {
        var settings = new Dictionary<string, string?> { ["ConnectionStrings:Database"] = ConnectionString };
        if (bootstrapPassword != null) settings["Bootstrap:AdminPassword"] = bootstrapPassword;
        if (bootstrapEmail != null) settings["Bootstrap:AdminEmail"] = bootstrapEmail;
        if (adminNome != null) settings["Bootstrap:AdminNome"] = adminNome;

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(ConnectionString));
        return services.BuildServiceProvider();
    }

    private AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).Options);

    [Fact]
    public async Task Production_applies_migrations_without_demo_seed()
    {
        using (var services = BuildServices(bootstrapPassword: null))
            await DbInitializer.InitializeAsync(services, Environment("Production"));

        using var db = NewContext();
        Assert.NotEmpty(await db.Database.GetAppliedMigrationsAsync());
        Assert.Empty(await db.Usuarios.ToListAsync());
        Assert.Empty(await db.Pessoas.ToListAsync());
        Assert.Empty(await db.Imoveis.ToListAsync());
        Assert.Empty(await db.Contratos.ToListAsync());
        Assert.Empty(await db.Clausulas.ToListAsync());
    }

    [Fact]
    public async Task Production_bootstraps_single_admin_from_environment_and_is_idempotent()
    {
        using (var services = BuildServices("bootstrap-pass-123", "ops@imobiliaria.local"))
            await DbInitializer.InitializeAsync(services, Environment("Production"));

        using (var db = NewContext())
        {
            var admin = Assert.Single(await db.Usuarios.ToListAsync());
            Assert.Equal(UsuarioRole.Admin, admin.Role);
            Assert.Equal("ops@imobiliaria.local", admin.Email);
            Assert.True(BCrypt.Net.BCrypt.Verify("bootstrap-pass-123", admin.SenhaHash));
        }

        // A second boot (even with a different password) must not duplicate or overwrite.
        using (var services = BuildServices("other-pass-456"))
            await DbInitializer.InitializeAsync(services, Environment("Production"));

        using (var db = NewContext())
            Assert.Single(await db.Usuarios.ToListAsync());
    }

    [Fact]
    public async Task Production_bootstrap_falls_back_to_defaults_when_env_values_are_blank()
    {
        using (var services = BuildServices("bootstrap-pass-123", bootstrapEmail: "", adminNome: "   "))
            await DbInitializer.InitializeAsync(services, Environment("Production"));

        using var db = NewContext();
        var admin = Assert.Single(await db.Usuarios.ToListAsync());
        Assert.Equal("admin@imobiliaria.local", admin.Email);
        Assert.Equal("Administrador", admin.Nome);
    }

    [Fact]
    public async Task Production_bootstrap_lowercases_the_admin_email()
    {
        using (var services = BuildServices("bootstrap-pass-123", "Ops@Imobiliaria.Local"))
            await DbInitializer.InitializeAsync(services, Environment("Production"));

        using var db = NewContext();
        var admin = Assert.Single(await db.Usuarios.ToListAsync());
        Assert.Equal("ops@imobiliaria.local", admin.Email);
    }

    [Fact]
    public async Task Production_bootstrap_rejects_an_invalid_admin_email()
    {
        using var services = BuildServices("bootstrap-pass-123", "not-an-email");
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => DbInitializer.InitializeAsync(services, Environment("Production")));
        Assert.Contains("Bootstrap__AdminEmail", ex.Message);
    }

    [Fact]
    public async Task Production_fails_fast_instead_of_creating_a_missing_database()
    {
        var missing = "imobi_prod_missing_" + Guid.NewGuid().ToString("N")[..12];
        var cs = new NpgsqlConnectionStringBuilder(ApiFixture.BaseConnectionString) { Database = missing }.ConnectionString;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Database"] = cs }).Build());
        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(cs));
        using var provider = services.BuildServiceProvider();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => DbInitializer.InitializeAsync(provider, Environment("Production")));
        Assert.Contains(missing, ex.Message);
        Assert.False(await DatabaseExistsAsync(missing));
    }
}
