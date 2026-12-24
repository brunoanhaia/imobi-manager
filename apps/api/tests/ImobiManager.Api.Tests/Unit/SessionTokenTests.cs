using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ImobiManager.Api.Auth;
using ImobiManager.Api.Domain;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

public class SessionTokenTests
{
    private static ClaimsPrincipal WithClaims(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, "Test"));

    [Fact]
    public void UserId_ReadsMappedNameIdentifier()
    {
        Assert.Equal(7, SessionToken.UserId(WithClaims(new Claim(ClaimTypes.NameIdentifier, "7"))));
    }

    [Fact]
    public void UserId_FallsBackToSubClaim()
    {
        Assert.Equal(9, SessionToken.UserId(WithClaims(new Claim("sub", "9"))));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("abc")]
    public void UserId_MissingOrInvalid_ReturnsNull(string? value)
    {
        var claims = value is null ? Array.Empty<Claim>() : new[] { new Claim(ClaimTypes.NameIdentifier, value) };
        Assert.Null(SessionToken.UserId(WithClaims(claims)));
    }

    [Fact]
    public void IsCurrent_MatchingVersionAndActive_IsTrue()
    {
        var principal = WithClaims(new Claim(SessionToken.VersionClaim, "3"));
        Assert.True(SessionToken.IsCurrent(principal, tokenVersion: 3, ativo: true));
    }

    [Fact]
    public void IsCurrent_VersionMismatch_IsFalse()
    {
        var principal = WithClaims(new Claim(SessionToken.VersionClaim, "3"));
        Assert.False(SessionToken.IsCurrent(principal, tokenVersion: 4, ativo: true));
    }

    [Fact]
    public void IsCurrent_InactiveUser_IsFalse()
    {
        var principal = WithClaims(new Claim(SessionToken.VersionClaim, "3"));
        Assert.False(SessionToken.IsCurrent(principal, tokenVersion: 3, ativo: false));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("x")]
    public void IsCurrent_MissingOrInvalidClaim_IsFalse(string? version)
    {
        var claims = version is null
            ? Array.Empty<Claim>()
            : new[] { new Claim(SessionToken.VersionClaim, version) };
        Assert.False(SessionToken.IsCurrent(WithClaims(claims), tokenVersion: 0, ativo: true));
    }

    [Fact]
    public void Token_ContainsCurrentTokenVersionClaim()
    {
        var options = new JwtOptions { Secret = new string('s', 48), ExpiracaoHoras = 8, Emissor = "imobi-manager" };
        var service = new JwtTokenService(options);
        var usuario = new Usuario
        {
            Id = 42, Nome = "Admin", Email = "admin@test.local", Role = UsuarioRole.Admin, Ativo = true, TokenVersion = 5
        };

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(service.GerarToken(usuario));

        Assert.Equal("42", jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.Sub).Value);
        Assert.Equal("5", jwt.Claims.Single(c => c.Type == SessionToken.VersionClaim).Value);
        Assert.NotEmpty(Encoding.UTF8.GetBytes(jwt.RawData));
    }
}
