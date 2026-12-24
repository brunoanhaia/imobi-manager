using System.Security.Claims;
using ImobiManager.Api.Common;
using ImobiManager.Api.Domain;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

public class CurrentUserTests
{
    private static CurrentUser ComClaims(params Claim[] claims) =>
        new(new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"))
            }
        });

    [Fact]
    public void Id_LeNameIdentifier_RemapeadoDeSub()
    {
        var user = ComClaims(new Claim(ClaimTypes.NameIdentifier, "7"));
        Assert.Equal(7, user.Id);
    }

    [Fact]
    public void Id_UsaSub_QuandoMapInboundClaimsDesligado()
    {
        var user = ComClaims(new Claim("sub", "9"));
        Assert.Equal(9, user.Id);
    }

    [Fact]
    public void Role_Valida_MapeiaPerfil()
    {
        Assert.Equal(UsuarioRole.Admin, ComClaims(new Claim(ClaimTypes.Role, "Admin")).Role);
        Assert.Equal(UsuarioRole.Financeiro, ComClaims(new Claim(ClaimTypes.Role, "Financeiro")).Role);
        Assert.Equal(UsuarioRole.Corretor, ComClaims(new Claim(ClaimTypes.Role, "Corretor")).Role);
    }

    [Theory]
    [InlineData("Invalido")]
    [InlineData(null)]
    public void Role_AusenteOuInvalida_FalhaFechado(string? role)
    {
        var claims = role is null ? Array.Empty<Claim>() : new[] { new Claim(ClaimTypes.Role, role) };
        Assert.Throws<InvalidOperationException>(() => ComClaims(claims).Role);
    }
}
