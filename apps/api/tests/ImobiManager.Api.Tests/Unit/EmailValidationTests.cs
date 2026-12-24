using ImobiManager.Api.Common;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

/// <summary>Issue #33 — only a single bare address is accepted (no recipient list, no header injection).</summary>
public class EmailValidationTests
{
    [Theory]
    [InlineData("maria.souza@email.com")]
    [InlineData("contato@horizonteconstrutora.com.br")]
    [InlineData("a+b@sub.dominio.io")]
    public void EnderecoUnicoValido_AceitaEnderecoSimples(string email) =>
        Assert.True(Email.EnderecoUnicoValido(email));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("maria.souza")]
    [InlineData("maria@")]
    [InlineData("@email.com")]
    [InlineData("maria.souza@email.com,terceiro@outra.com")]
    [InlineData("maria.souza@email.com; terceiro@outra.com")]
    [InlineData("Maria <maria.souza@email.com>")]
    [InlineData("maria.souza@email.com\r\nBcc: terceiro@outra.com")]
    [InlineData(" maria.souza@email.com")]
    public void EnderecoUnicoValido_RejeitaListaOuEnderecoMalformado(string? email) =>
        Assert.False(Email.EnderecoUnicoValido(email));

    [Fact]
    public void EnderecoUnicoValido_RejeitaAcimaDe200Caracteres() =>
        Assert.False(Email.EnderecoUnicoValido(new string('a', 200) + "@email.com"));
}
