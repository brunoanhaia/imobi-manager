using System.Net;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Notificacoes;
using ImobiManager.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>HTTP hardening checks from issues #28, #30, #32 and #34.</summary>
public class SecurityHardeningTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _api;

    public SecurityHardeningTests(ApiFixture api)
    {
        _api = api;
    }

    [Fact]
    public async Task UnauthorizedResponse_IncludesSecurityHeaders()
    {
        var resposta = await _api.Client().GetAsync("/api/dashboard");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.Equal("nosniff", resposta.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", resposta.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", resposta.Headers.GetValues("Referrer-Policy").Single());
    }

    [Fact]
    public async Task AuthenticatedResponse_IsNotCacheable()
    {
        var client = await _api.ClienteAdminAsync();

        var resposta = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("no-store", resposta.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Login_LocksOutAccountAndIpPair_OtherIpStillWorks()
    {
        var email = $"lockout-{Guid.NewGuid():N}@example.com";
        const string senha = "Str0ng!Password#2026";
        var admin = await _api.ClienteAdminAsync();
        var criado = await admin.PostAsync("/api/usuarios",
            ApiFixture.Json(new { nome = "Lockout Reset", email, senha, role = "Corretor" }));
        criado.EnsureSuccessStatusCode();

        var client = _api.Client();
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            var resposta = await client.PostAsync("/api/auth/login",
                ApiFixture.Json(new { email, senha = "wrong-password" }));

            var esperado = attempt < 5 ? HttpStatusCode.Unauthorized : HttpStatusCode.TooManyRequests;
            Assert.Equal(esperado, resposta.StatusCode);
        }

        var bloqueada = await client.PostAsync("/api/auth/login", ApiFixture.Json(new { email, senha }));
        Assert.Equal(HttpStatusCode.TooManyRequests, bloqueada.StatusCode);

        using var scope = _api.Services.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var outroIp = await auth.LoginAsync(new LoginRequest(email, senha), "203.0.113.42");
        Assert.False(string.IsNullOrWhiteSpace(outroIp.Token));
    }

    [Fact]
    public async Task NotificationClaim_IsUniqueUntilReleased()
    {
        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = new NotificacaoService(db, Options.Create(new SmtpOptions()),
            NullLogger<NotificacaoService>.Instance);
        var mensalidadeId = await db.Mensalidades.Select(m => m.Id).FirstAsync();
        var date = new DateOnly(2099, 1, 2);

        var claim = await service.TryClaimAsync(mensalidadeId, NotificationType.Vencimento, date);
        Assert.NotNull(claim);
        Assert.Null(await service.TryClaimAsync(mensalidadeId, NotificationType.Vencimento, date));

        Assert.True(await service.ReleaseClaimAsync(claim!));
        var retry = await service.TryClaimAsync(mensalidadeId, NotificationType.Vencimento, date);
        Assert.NotNull(retry);
        Assert.True(await service.ReleaseClaimAsync(retry!));

        var missing = new NotificationLog { Id = int.MaxValue, MensalidadeId = mensalidadeId, Type = NotificationType.Vencimento, Date = date };
        Assert.False(await service.ReleaseClaimAsync(missing));
    }

    [Fact]
    public async Task Login_WithInvalidEmail_Returns400()
    {
        var resposta = await _api.Client().PostAsync("/api/auth/login",
            ApiFixture.Json(new { email = "not-an-email", senha = "whatever" }));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }
}
