using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// Sobe a API completa em memória apontando para um banco PostgreSQL único
/// por classe de teste (criado, migrado e semeado pelo próprio startup).
/// CI: defina TEST_POSTGRES; local: usa o servidor de desenvolvimento.
/// </summary>
public class ApiFixture : WebApplicationFactory<Program>
{
    private string? _tokenAdmin;
    private readonly object _lock = new();

    public ApiFixture()
    {
        var nomeBanco = "imobi_test_" + Guid.NewGuid().ToString("N")[..12];
        var builder = new NpgsqlConnectionStringBuilder(BaseConnectionString) { Database = nomeBanco };
        TestConnection = builder.ConnectionString;
    }

    public static string BaseConnectionString =>
        Environment.GetEnvironmentVariable("TEST_POSTGRES")
        ?? "Host=127.0.0.1;Port=5433;Username=postgres;Password=***REMOVED***";

    public string TestConnection { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing"); // não sobe Hangfire server/jobs (ver Program.cs)
        builder.UseSetting("ConnectionStrings:Database", TestConnection);
    }

    public HttpClient Client() => CreateClient();

    public async Task<string> TokenAdminAsync()
    {
        lock (_lock)
        {
            if (_tokenAdmin != null) return _tokenAdmin;
        }
        var token = await LoginAsync(Client(), "admin@imobiliaria.local", "***REMOVED***");
        lock (_lock) _tokenAdmin = token;
        return token;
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
