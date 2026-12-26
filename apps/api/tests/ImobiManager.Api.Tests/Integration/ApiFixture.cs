using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// Sobe a API completa em memória apontando para um banco PostgreSQL único
/// por classe de teste (criado, migrado e semeado pelo próprio startup).
/// CI: defina TEST_POSTGRES; local: usa o servidor de desenvolvimento.
/// Segredos e senhas do seed são gerados em memória a cada execução — nada
/// sensível fica versionado no repositório.
/// </summary>
public class ApiFixture : WebApplicationFactory<Program>
{
    public const string EmailAdmin = "admin@imobiliaria.local";
    public const string EmailCorretora = "corretora@imobiliaria.local";
    public const string EmailFinanceiro = "financeiro@imobiliaria.local";

    public static readonly string JwtSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    public static readonly string PublicToken = "test-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
    public static readonly string PublicFeedsToken = "feeds-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
    public static readonly string SenhaAdmin = "test-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();
    public static readonly string SenhaCorretora = "test-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();
    public static readonly string SenhaFinanceiro = "test-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();

    private const string DatabasePrefix = "imobi_test_";

    /// <summary>Only fixture-created databases match; manual/QA databases are never dropped.</summary>
    private static readonly Regex FixtureDatabaseName = new(@"^imobi_test_[0-9a-f]{12}$");

    private string? _tokenAdmin;
    private readonly object _lock = new();
    private readonly string _databaseName;
    private int _cleanupStarted;

    public AdjustableClock Clock { get; } = new();

    public ApiFixture()
    {
        _databaseName = DatabasePrefix + Guid.NewGuid().ToString("N")[..12];
        var builder = new NpgsqlConnectionStringBuilder(BaseConnectionString) { Database = _databaseName };
        TestConnection = builder.ConnectionString;
    }

    public static string BaseConnectionString =>
        Environment.GetEnvironmentVariable("TEST_POSTGRES")
        ?? "Host=127.0.0.1;Port=5433;Username=postgres";

    public string TestConnection { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing"); // não sobe Hangfire server/jobs (ver Program.cs)
        builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(Clock));
        builder.UseSetting("ConnectionStrings:Database", TestConnection);
        builder.UseSetting("Jwt:Secret", JwtSecret);
        builder.UseSetting("ApiPublica:Token", PublicToken);
        builder.UseSetting("ApiPublica:TokenFeeds", PublicFeedsToken);
        builder.UseSetting("Seed:AdminPassword", SenhaAdmin);
        builder.UseSetting("Seed:CorretorPassword", SenhaCorretora);
        builder.UseSetting("Seed:FinanceiroPassword", SenhaFinanceiro);
    }

    public HttpClient Client() => CreateClient();

    public string DatabaseName => _databaseName;

    /// <summary>Disposes the host (and its connection pools) first, then drops the fixture database.</summary>
    public override async ValueTask DisposeAsync()
    {
        try
        {
            await base.DisposeAsync();
        }
        finally
        {
            // Cleanup on its own thread so a failing host disposal cannot skip the drop, and the
            // drop never has to resume on a blocked synchronization context.
            await Task.Run(DropOwnDatabaseAsync);
        }
    }

    protected override void Dispose(bool disposing)
    {
        try
        {
            base.Dispose(disposing);
        }
        finally
        {
            if (disposing) Task.Run(DropOwnDatabaseAsync).GetAwaiter().GetResult();
        }
    }

    private Task DropOwnDatabaseAsync() =>
        Interlocked.Exchange(ref _cleanupStarted, 1) != 0
            ? Task.CompletedTask
            : DropDatabaseAsync(TestConnection);

    /// <summary>
    /// Drops a test database created by this fixture. Connection strings naming any other
    /// database (for example leftover manual/QA databases) are ignored.
    /// </summary>
    internal static async Task DropDatabaseAsync(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var database = builder.Database;
        if (string.IsNullOrEmpty(database) || !FixtureDatabaseName.IsMatch(database)) return;

        builder.Database = "postgres";
        await using var connection = new NpgsqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        // WITH (FORCE) terminates the fixture's pooled/background sessions, so one command is enough.
        await using var command = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{database}\" WITH (FORCE)", connection);
        await command.ExecuteNonQueryAsync();
    }

    internal static async Task<bool> DatabaseExistsAsync(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var database = builder.Database;
        builder.Database = "postgres";
        await using var connection = new NpgsqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = @name", connection);
        command.Parameters.AddWithValue("name", database!);
        return await command.ExecuteScalarAsync() is not null;
    }

    /// <summary>Cliente da API pública com o token do site no header X-Api-Token.</summary>
    public HttpClient ClienteSite()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Token", PublicToken);
        return client;
    }

    /// <summary>Cliente da API pública com o token dos feeds/portais no header X-Api-Token.</summary>
    public HttpClient ClienteFeeds()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Token", PublicFeedsToken);
        return client;
    }

    public async Task<string> TokenAdminAsync()
    {
        lock (_lock)
        {
            if (_tokenAdmin != null) return _tokenAdmin;
        }
        var token = await LoginAsync(Client(), EmailAdmin, SenhaAdmin);
        lock (_lock) _tokenAdmin = token;
        return token;
    }

    /// <summary>
    /// Drops the cached admin token after a change that revokes it (#16): deactivating the seed admin
    /// bumps its TokenVersion, so the next <see cref="ClienteAdminAsync"/> signs in again.
    /// </summary>
    public void InvalidateAdminToken()
    {
        lock (_lock) _tokenAdmin = null;
    }

    public async Task<HttpClient> ClienteAutenticadoAsync(string email, string senha)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await LoginAsync(client, email, senha));
        return client;
    }

    public async Task<HttpClient> ClienteAdminAsync()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await TokenAdminAsync());
        return client;
    }

    private static async Task<string> LoginAsync(HttpClient client, string email, string senha)
    {
        var resposta = await client.PostAsync("/api/auth/login", Json(new { email, senha }));
        resposta.EnsureSuccessStatusCode();
        var json = await LerJsonAsync(resposta);
        return json.GetProperty("token").GetString()!;
    }

    // -------------------------------------------------------------- helpers de HTTP/JSON

    public static StringContent Json(object corpo) =>
        new(System.Text.Json.JsonSerializer.Serialize(corpo), MediaTypeHeaderValue.Parse("application/json"));

    /// <summary>1x1 transparent PNG (real magic bytes and chunks) for upload tests.</summary>
    public static byte[] PngBytes() =>
        Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    public static async Task<JsonElement> LerJsonAsync(HttpResponseMessage resposta)
    {
        var texto = await resposta.Content.ReadAsStringAsync();
        return JsonDocument.Parse(texto).RootElement;
    }

    public static async Task<JsonElement> GetJsonAsync(HttpClient client, string url)
    {
        var resposta = await client.GetAsync(url);
        resposta.EnsureSuccessStatusCode();
        return await LerJsonAsync(resposta);
    }
}

/// <summary>Test clock; when unset it delegates to the system clock.</summary>
public sealed class AdjustableClock : TimeProvider
{
    public DateTime? FixedUtcNow { get; set; }

    public override DateTimeOffset GetUtcNow() =>
        FixedUtcNow is { } utcNow
            ? new DateTimeOffset(utcNow, TimeSpan.Zero)
            : DateTimeOffset.UtcNow;
}
