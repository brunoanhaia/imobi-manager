using ImobiManager.Api.Common;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Services;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

public class UsuarioServiceValidationTests
{
    [Theory]
    [InlineData("Admin", UsuarioRole.Admin)]
    [InlineData("Corretor", UsuarioRole.Corretor)]
    [InlineData("Financeiro", UsuarioRole.Financeiro)]
    [InlineData("  admin ", UsuarioRole.Admin)]
    public void ParseRole_AceitaNomesCanonicos(string role, UsuarioRole esperado)
        => Assert.Equal(esperado, UsuarioService.ParseRole(role));

    [Theory]
    [InlineData("999")] // undefined numeric value
    [InlineData("4")]
    [InlineData("1")] // numeric aliases are not profile names
    [InlineData("1,2")] // combined flags string
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("SuperAdmin")]
    [InlineData(null)]
    public void ParseRole_RejeitaRotaArbitraria(string? role)
        => Assert.Throws<ValidationException>(() => UsuarioService.ParseRole(role));

    [Fact]
    public void ValidarNome_RemoveEspacosETruncaLimite()
    {
        Assert.Equal("Maria", UsuarioService.ValidarNome("  Maria  "));
        Assert.Equal(150, UsuarioService.ValidarNome(new string('a', 150)).Length);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void ValidarNome_RejeitaVazio(string? nome)
        => Assert.Throws<ValidationException>(() => UsuarioService.ValidarNome(nome));

    [Fact]
    public void ValidarNome_RejeitaAcimaDe150()
        => Assert.Throws<ValidationException>(() => UsuarioService.ValidarNome(new string('a', 151)));

    [Theory]
    [InlineData("maria@email.com")]
    [InlineData("  Maria.Souza+tag@Email.COM.BR  ")]
    public void ValidarEmail_NormalizaEnderecoValido(string email)
        => Assert.Equal(email.Trim().ToLowerInvariant(), UsuarioService.ValidarEmail(email));

    [Fact]
    public void ValidarEmail_AceitaEnderecoComAspas()
        => Assert.Equal("\"a@b\"@example.com", UsuarioService.ValidarEmail("\"a@b\"@example.com"));

    [Theory]
    [InlineData("")]
    [InlineData("sem-arroba")]
    [InlineData("maria@")]
    [InlineData("maria@localhost")] // host sem ponto
    [InlineData("Maria <maria@email.com>")] // display name não é e-mail puro
    [InlineData("maria @email.com")] // espaço local
    public void ValidarEmail_RejeitaFormatoInvalido(string email)
        => Assert.Throws<ValidationException>(() => UsuarioService.ValidarEmail(email));

    [Fact]
    public void ValidarEmail_RejeitaAcimaDe200()
    {
        var email = new string('a', 189) + "@email.com"; // 199
        Assert.Equal(email, UsuarioService.ValidarEmail(email));
        Assert.Throws<ValidationException>(() => UsuarioService.ValidarEmail(new string('a', 191) + "@email.com")); // 201
    }

    [Fact]
    public void ValidarSenha_AceitaSenhaValida()
        => UsuarioService.ValidarSenha("SenhaValida1!");

    [Theory]
    [InlineData("")]
    [InlineData("        ")]
    [InlineData("1234567")]
    [InlineData("Senha1234567")] // no special character
    [InlineData("senha1234567!")] // no uppercase
    [InlineData(null)]
    public void ValidarSenha_RejeitaVaziaOuInvalida(string? senha)
        => Assert.Throws<ValidationException>(() => UsuarioService.ValidarSenha(senha));

    [Fact]
    public void ValidarSenha_RejeitaAcimaDe72Caracteres()
    {
        var valid72 = "Aa1!" + new string('a', 68);
        Assert.Equal(72, valid72.Length);
        UsuarioService.ValidarSenha(valid72);
        Assert.Throws<ValidationException>(() => UsuarioService.ValidarSenha(valid72 + "a"));
    }

    [Fact]
    public void ValidarSenha_RejeitaAcimaDe72BytesUtf8()
    {
        var limite = "Aa1!" + new string('é', 34); // 38 chars, 72 bytes
        Assert.Equal(72, System.Text.Encoding.UTF8.GetByteCount(limite));
        UsuarioService.ValidarSenha(limite);

        var acima = "Aa1!" + new string('é', 35); // 39 chars, 74 bytes
        Assert.True(acima.Length < 72);
        Assert.Throws<ValidationException>(() => UsuarioService.ValidarSenha(acima));
    }
}
