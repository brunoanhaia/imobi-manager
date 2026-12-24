using System.Net;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// Issue #16 — issued JWTs are revoked when the user is deactivated, has the role changed
/// or has the password changed (TokenVersion checked on every authenticated request).
/// </summary>
public class AuthRevocationTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _api;

    public AuthRevocationTests(ApiFixture api) => _api = api;

    private async Task<int> CriarUsuarioAsync(string email, string senha, string role = "Corretor")
    {
        var admin = await _api.ClienteAdminAsync();
        var resposta = await admin.PostAsync("/api/usuarios",
            ApiFixture.Json(new { nome = "Revocation Test", email, senha, role }));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var json = await ApiFixture.LerJsonAsync(resposta);
        return json.GetProperty("id").GetInt32();
    }

    [Fact]
    public async Task Deactivation_RevokesIssuedToken()
    {
        var email = $"deactivated-{Guid.NewGuid():N}@imobi.test";
        var id = await CriarUsuarioAsync(email, "SenhaInicial123");
        var userClient = await _api.ClienteAutenticadoAsync(email, "SenhaInicial123");
        Assert.Equal(HttpStatusCode.OK, (await userClient.GetAsync("/api/auth/me")).StatusCode);

        var admin = await _api.ClienteAdminAsync();
        var resposta = await admin.PutAsync($"/api/usuarios/{id}",
            ApiFixture.Json(new { nome = "Revocation Test", role = "Corretor", ativo = false }));
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await userClient.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task RoleChange_RevokesIssuedToken_AndNewLoginCarriesNewRole()
    {
        var email = $"role-{Guid.NewGuid():N}@imobi.test";
        var id = await CriarUsuarioAsync(email, "SenhaInicial123");
        var userClient = await _api.ClienteAutenticadoAsync(email, "SenhaInicial123");
        var me = await ApiFixture.GetJsonAsync(userClient, "/api/auth/me");
        Assert.Equal("Corretor", me.GetProperty("role").GetString());

        var admin = await _api.ClienteAdminAsync();
        var resposta = await admin.PutAsync($"/api/usuarios/{id}",
            ApiFixture.Json(new { nome = "Revocation Test", role = "Financeiro", ativo = true }));
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await userClient.GetAsync("/api/auth/me")).StatusCode);

        var relogged = await _api.ClienteAutenticadoAsync(email, "SenhaInicial123");
        var fresh = await ApiFixture.GetJsonAsync(relogged, "/api/auth/me");
        Assert.Equal("Financeiro", fresh.GetProperty("role").GetString());
    }

    [Fact]
    public async Task PasswordChange_RevokesIssuedToken()
    {
        var email = $"password-{Guid.NewGuid():N}@imobi.test";
        var id = await CriarUsuarioAsync(email, "SenhaInicial123");
        var userClient = await _api.ClienteAutenticadoAsync(email, "SenhaInicial123");
        Assert.Equal(HttpStatusCode.OK, (await userClient.GetAsync("/api/auth/me")).StatusCode);

        var admin = await _api.ClienteAdminAsync();
        var resposta = await admin.PutAsync($"/api/usuarios/{id}/senha",
            ApiFixture.Json(new { novaSenha = "SenhaNova456" }));
        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await userClient.GetAsync("/api/auth/me")).StatusCode);

        var oldPassword = await _api.Client().PostAsync("/api/auth/login",
            ApiFixture.Json(new { email, senha = "SenhaInicial123" }));
        Assert.Equal(HttpStatusCode.BadRequest, oldPassword.StatusCode);

        var newPassword = await _api.ClienteAutenticadoAsync(email, "SenhaNova456");
        Assert.Equal(HttpStatusCode.OK, (await newPassword.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task UpdateWithoutRoleOrActivationChange_KeepsTokenValid()
    {
        var email = $"unchanged-{Guid.NewGuid():N}@imobi.test";
        var id = await CriarUsuarioAsync(email, "SenhaInicial123");
        var userClient = await _api.ClienteAutenticadoAsync(email, "SenhaInicial123");

        var admin = await _api.ClienteAdminAsync();
        var resposta = await admin.PutAsync($"/api/usuarios/{id}",
            ApiFixture.Json(new { nome = "Renamed User", role = "Corretor", ativo = true }));
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await userClient.GetAsync("/api/auth/me")).StatusCode);
    }
}
