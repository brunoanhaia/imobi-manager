using System.Reflection;
using ImobiManager.Api.Controllers;
using ImobiManager.Api.Controllers.PublicApi;
using Microsoft.AspNetCore.RateLimiting;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

/// <summary>Guards the rate limit policy attached to each controller action.</summary>
public class RateLimitAttributesTests
{
    private static string? PolicyOf(Type controller, string action) =>
        controller.GetMethod(action)!.GetCustomAttribute<EnableRateLimitingAttribute>()?.PolicyName;

    [Theory]
    [InlineData(nameof(ApiPublicaController.Imoveis), "publica")]
    [InlineData(nameof(ApiPublicaController.Imovel), "publica")]
    [InlineData(nameof(ApiPublicaController.Foto), "publica")]
    [InlineData(nameof(ApiPublicaController.Feed), "feeds")]
    [InlineData(nameof(ApiPublicaController.Lead), "leads")]
    public void PublicApi_Actions_HaveExpectedPolicy(string action, string expected)
    {
        Assert.Equal(expected, PolicyOf(typeof(ApiPublicaController), action));
    }

    [Fact]
    public void PublicApi_Controller_HasNoOverridingPolicy()
    {
        Assert.Null(typeof(ApiPublicaController).GetCustomAttribute<EnableRateLimitingAttribute>());
    }

    [Theory]
    [InlineData(typeof(ContratosController), "Pdf")]
    [InlineData(typeof(MensalidadesController), "Recibo")]
    [InlineData(typeof(PrestacaoController), "Gerar")]
    [InlineData(typeof(InformesController), "Gerar")]
    [InlineData(typeof(VistoriasDetalheController), "Laudo")]
    public void PdfActions_HavePdfPolicy(Type controller, string action)
    {
        Assert.Equal("pdf", PolicyOf(controller, action));
    }

    [Fact]
    public void Login_HasLoginPolicy()
    {
        Assert.Equal("login", PolicyOf(typeof(AuthController), "Login"));
    }
}
