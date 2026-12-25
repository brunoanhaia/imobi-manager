using System.Net;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// Gestão de usuários (#17): bloqueio de desativação/rebaixamento do último Admin
/// ativo, rejeição de perfis arbitrários e validação de nome/e-mail/senha.
/// Cada teste restaura o Admin do seed como único Admin ativo.
/// </summary>
public class UsuariosAdminTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _api;

    public UsuariosAdminTests(ApiFixture api) => _api = api;

    private static async Task<int> AdminIdAsync(HttpClient admin)
    {
        var eu = await ApiFixture.GetJsonAsync(admin, "/api/auth/me");
        return eu.GetProperty("id").GetInt32();
    }

    [Fact]
    public async Task Atualizar_DesativarUnicoAdminAtivo_Retorna409()
    {
        var admin = await _api.ClienteAdminAsync();
        var adminId = await AdminIdAsync(admin);

        var resposta = await admin.PutAsync($"/api/usuarios/{adminId}",
            ApiFixture.Json(new { nome = "Administrador", role = "Admin", ativo = false }));

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        var json = await ApiFixture.LerJsonAsync(resposta);
        Assert.Equal("Não é possível desativar ou rebaixar o único Admin ativo.", json.GetProperty("title").GetString());

        // Estado preservado: nada foi gravado.
        var usuarios = await ApiFixture.GetJsonAsync(admin, "/api/usuarios");
        var alvo = usuarios.EnumerateArray().Single(u => u.GetProperty("id").GetInt32() == adminId);
        Assert.True(alvo.GetProperty("ativo").GetBoolean());
        Assert.Equal("Admin", alvo.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Atualizar_RebaixarUnicoAdminAtivo_Retorna409()
    {
        var admin = await _api.ClienteAdminAsync();
        var adminId = await AdminIdAsync(admin);

        var resposta = await admin.PutAsync($"/api/usuarios/{adminId}",
            ApiFixture.Json(new { nome = "Administrador", role = "Corretor", ativo = true }));

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);

        var usuarios = await ApiFixture.GetJsonAsync(admin, "/api/usuarios");
        var alvo = usuarios.EnumerateArray().Single(u => u.GetProperty("id").GetInt32() == adminId);
        Assert.Equal("Admin", alvo.GetProperty("role").GetString());
    }

    [Theory]
    [InlineData("999")]
    [InlineData("1")]
    [InlineData("1,2")]
    [InlineData("SuperAdmin")]
    public async Task Atualizar_RoleArbitraria_Retorna400(string role)
    {
        var admin = await _api.ClienteAdminAsync();
        var adminId = await AdminIdAsync(admin);

        var resposta = await admin.PutAsync($"/api/usuarios/{adminId}",
            ApiFixture.Json(new { nome = "Administrador", role, ativo = true }));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var json = await ApiFixture.LerJsonAsync(resposta);
        Assert.Equal("Perfil inválido.", json.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Criar_EntradaInvalida_Retorna400()
    {
        var admin = await _api.ClienteAdminAsync();
        var casos = new[]
        {
            new { nome = "Novo Usuário", email = "sem-arroba", senha = "SenhaValida1", role = "Corretor" },
            new { nome = "   ", email = $"vazio-{Guid.NewGuid():N}@imobiliaria.local", senha = "SenhaValida1", role = "Corretor" },
            new { nome = "Novo Usuário", email = $"espacos-{Guid.NewGuid():N}@imobiliaria.local", senha = "        ", role = "Corretor" },
            new { nome = "Novo Usuário", email = $"longa-{Guid.NewGuid():N}@imobiliaria.local", senha = new string('a', 73), role = "Corretor" },
            new { nome = "Novo Usuário", email = $"perfil-{Guid.NewGuid():N}@imobiliaria.local", senha = "SenhaValida1", role = "999" }
        };

        foreach (var caso in casos)
        {
            var resposta = await admin.PostAsync("/api/usuarios", ApiFixture.Json(caso));
            Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        }
    }

    [Fact]
    public async Task TrocarSenha_SenhaSoEspacos_Retorna400()
    {
        var admin = await _api.ClienteAdminAsync();
        var email = $"corretor-{Guid.NewGuid():N}@imobiliaria.local";
        const string senhaInicial = "SenhaInicial1!";

        var criacao = await admin.PostAsync("/api/usuarios", ApiFixture.Json(new
        {
            nome = "Corretor Teste", email, senha = senhaInicial, role = "Corretor"
        }));
        Assert.Equal(HttpStatusCode.Created, criacao.StatusCode);
        var criado = await ApiFixture.LerJsonAsync(criacao);
        var id = criado.GetProperty("id").GetInt32();

        var invalida = await admin.PutAsync($"/api/usuarios/{id}/senha",
            ApiFixture.Json(new { novaSenha = "        " }));
        Assert.Equal(HttpStatusCode.BadRequest, invalida.StatusCode);

        var valida = await admin.PutAsync($"/api/usuarios/{id}/senha",
            ApiFixture.Json(new { novaSenha = "NovaSenha123!" }));
        Assert.Equal(HttpStatusCode.NoContent, valida.StatusCode);
        var client = await _api.ClienteAutenticadoAsync(email, "NovaSenha123!");
        Assert.NotNull(client);
    }

    [Fact]
    public async Task Atualizar_ComOutroAdminAtivo_PermiteDesativar()
    {
        var admin = await _api.ClienteAdminAsync();
        var adminId = await AdminIdAsync(admin);
        var emailAdmin2 = $"admin2-{Guid.NewGuid():N}@imobiliaria.local";
        const string senhaAdmin2 = "SenhaAdmin2!2026";

        var criacao = await admin.PostAsync("/api/usuarios", ApiFixture.Json(new
        {
            nome = "Segundo Admin", email = emailAdmin2, senha = senhaAdmin2, role = "Admin"
        }));
        Assert.Equal(HttpStatusCode.Created, criacao.StatusCode);
        var admin2Id = (await ApiFixture.LerJsonAsync(criacao)).GetProperty("id").GetInt32();
        var admin2 = await _api.ClienteAutenticadoAsync(emailAdmin2, senhaAdmin2);

        try
        {
            var desativa = await admin.PutAsync($"/api/usuarios/{adminId}",
                ApiFixture.Json(new { nome = "Administrador", role = "Admin", ativo = false }));
            Assert.Equal(HttpStatusCode.OK, desativa.StatusCode);
            var json = await ApiFixture.LerJsonAsync(desativa);
            Assert.False(json.GetProperty("ativo").GetBoolean());
        }
        finally
        {
            _api.InvalidateAdminToken(); // before cleanup: deactivating the seed admin revoked its token
            // Restaura o Admin do seed como único Admin ativo (demais testes dependem disso).
            await admin2.PutAsync($"/api/usuarios/{adminId}",
                ApiFixture.Json(new { nome = "Administrador", role = "Admin", ativo = true }));
            await admin2.PutAsync($"/api/usuarios/{admin2Id}",
                ApiFixture.Json(new { nome = "Segundo Admin", role = "Admin", ativo = false }));
        }

        // Deactivating and reactivating the seed admin revoked its cached token (#16).
        admin = await _api.ClienteAdminAsync();
        var usuarios = await ApiFixture.GetJsonAsync(admin, "/api/usuarios");
        var seed = usuarios.EnumerateArray().Single(u => u.GetProperty("id").GetInt32() == adminId);
        Assert.True(seed.GetProperty("ativo").GetBoolean());
        var segundo = usuarios.EnumerateArray().Single(u => u.GetProperty("id").GetInt32() == admin2Id);
        Assert.False(segundo.GetProperty("ativo").GetBoolean());
    }
}
