using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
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

    // Validly signed token issued before TokenVersion existed: no "ver" claim.
    private static string SignedTokenWithoutVersion(int userId)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(ApiFixture.JwtSecret));
        var token = new JwtSecurityToken(
            issuer: "imobi-manager",
            audience: "imobi-manager",
            claims: [new Claim(JwtRegisteredClaimNames.Sub, userId.ToString(CultureInfo.InvariantCulture))],
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    [Fact]
    public async Task Deactivation_RevokesIssuedToken_AndReactivationKeepsItRevoked()
    {
        var email = $"deactivated-{Guid.NewGuid():N}@imobi.test";
        var id = await CriarUsuarioAsync(email, "SenhaInicial123!");
        var userClient = await _api.ClienteAutenticadoAsync(email, "SenhaInicial123!");
        Assert.Equal(HttpStatusCode.OK, (await userClient.GetAsync("/api/auth/me")).StatusCode);

        var admin = await _api.ClienteAdminAsync();
        var resposta = await admin.PutAsync($"/api/usuarios/{id}",
            ApiFixture.Json(new { nome = "Revocation Test", role = "Corretor", ativo = false }));
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await userClient.GetAsync("/api/auth/me")).StatusCode);

        var reativado = await admin.PutAsync($"/api/usuarios/{id}",
            ApiFixture.Json(new { nome = "Revocation Test", role = "Corretor", ativo = true }));
        Assert.Equal(HttpStatusCode.OK, reativado.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await userClient.GetAsync("/api/auth/me")).StatusCode);

        var relogged = await _api.ClienteAutenticadoAsync(email, "SenhaInicial123!");
        Assert.Equal(HttpStatusCode.OK, (await relogged.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task TokenWithoutVersionClaim_IsRejected()
    {
        var email = $"legacy-{Guid.NewGuid():N}@imobi.test";
        var id = await CriarUsuarioAsync(email, "SenhaInicial123!");
        var client = _api.Client();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", SignedTokenWithoutVersion(id));

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task RoleChange_RevokesIssuedToken_AndNewLoginCarriesNewRole()
    {
        var email = $"role-{Guid.NewGuid():N}@imobi.test";
        var id = await CriarUsuarioAsync(email, "SenhaInicial123!");
        var userClient = await _api.ClienteAutenticadoAsync(email, "SenhaInicial123!");
        var me = await ApiFixture.GetJsonAsync(userClient, "/api/auth/me");
        Assert.Equal("Corretor", me.GetProperty("role").GetString());

        var admin = await _api.ClienteAdminAsync();
        var resposta = await admin.PutAsync($"/api/usuarios/{id}",
            ApiFixture.Json(new { nome = "Revocation Test", role = "Financeiro", ativo = true }));
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await userClient.GetAsync("/api/auth/me")).StatusCode);

        var relogged = await _api.ClienteAutenticadoAsync(email, "SenhaInicial123!");
        var fresh = await ApiFixture.GetJsonAsync(relogged, "/api/auth/me");
        Assert.Equal("Financeiro", fresh.GetProperty("role").GetString());
    }

    [Fact]
    public async Task PasswordChange_RevokesIssuedToken()
    {
        var email = $"password-{Guid.NewGuid():N}@imobi.test";
        var id = await CriarUsuarioAsync(email, "SenhaInicial123!");
        var userClient = await _api.ClienteAutenticadoAsync(email, "SenhaInicial123!");
        Assert.Equal(HttpStatusCode.OK, (await userClient.GetAsync("/api/auth/me")).StatusCode);

        var admin = await _api.ClienteAdminAsync();
        var resposta = await admin.PutAsync($"/api/usuarios/{id}/senha",
            ApiFixture.Json(new { novaSenha = "SenhaNova456!" }));
        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await userClient.GetAsync("/api/auth/me")).StatusCode);

        var oldPassword = await _api.Client().PostAsync("/api/auth/login",
            ApiFixture.Json(new { email, senha = "SenhaInicial123!" }));
        Assert.Equal(HttpStatusCode.Unauthorized, oldPassword.StatusCode);

        var newPassword = await _api.ClienteAutenticadoAsync(email, "SenhaNova456!");
        Assert.Equal(HttpStatusCode.OK, (await newPassword.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task UpdateWithoutRoleOrActivationChange_KeepsTokenValid()
    {
        var email = $"unchanged-{Guid.NewGuid():N}@imobi.test";
        var id = await CriarUsuarioAsync(email, "SenhaInicial123!");
        var userClient = await _api.ClienteAutenticadoAsync(email, "SenhaInicial123!");

        var admin = await _api.ClienteAdminAsync();
        var resposta = await admin.PutAsync($"/api/usuarios/{id}",
            ApiFixture.Json(new { nome = "Renamed User", role = "Corretor", ativo = true }));
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await userClient.GetAsync("/api/auth/me")).StatusCode);
    }
}
