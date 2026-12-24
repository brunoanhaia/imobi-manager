using System.Security.Claims;
using ImobiManager.Api.Common;
using ImobiManager.Api.Domain;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

public class CurrentUserTests
{
    private static CurrentUser WithClaims(params Claim[] claims) =>
        new(new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"))
            }
        });

    [Fact]
    public void Id_ReadsMappedNameIdentifierFromSub()
    {
        var user = WithClaims(new Claim(ClaimTypes.NameIdentifier, "7"));
        Assert.Equal(7, user.Id);
    }

    [Fact]
    public void Id_UsesSub_WhenMapInboundClaimsDisabled()
    {
        var user = WithClaims(new Claim("sub", "9"));
        Assert.Equal(9, user.Id);
    }

    [Fact]
    public void Role_Valid_MapsProfile()
    {
        Assert.Equal(UsuarioRole.Admin, WithClaims(new Claim(ClaimTypes.Role, "Admin")).Role);
        Assert.Equal(UsuarioRole.Financeiro, WithClaims(new Claim(ClaimTypes.Role, "Financeiro")).Role);
        Assert.Equal(UsuarioRole.Corretor, WithClaims(new Claim(ClaimTypes.Role, "Corretor")).Role);
    }

    [Theory]
    [InlineData("Invalido")]
    [InlineData(null)]
    public void Role_MissingOrInvalid_FailsClosed(string? role)
    {
        var claims = role is null ? Array.Empty<Claim>() : new[] { new Claim(ClaimTypes.Role, role) };
        Assert.Throws<InvalidOperationException>(() => WithClaims(claims).Role);
    }
}
