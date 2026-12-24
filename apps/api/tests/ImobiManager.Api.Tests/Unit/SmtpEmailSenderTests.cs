using ImobiManager.Api.Notificacoes;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

/// <summary>Issue #33 — one recipient per message, built only from validated bare addresses.</summary>
public class SmtpEmailSenderTests
{
    private static readonly NotificacaoEmail Valida = new("maria.souza@email.com", "Assunto", "Corpo");

    [Fact]
    public void BuildMessage_UmUnicoDestinatario()
    {
        using var mensagem = SmtpEmailSender.BuildMessage("nao-responder@imobiliaria.local", Valida);

        Assert.Single(mensagem.To);
        Assert.Equal("maria.souza@email.com", mensagem.To[0].Address);
        Assert.Empty(mensagem.CC);
        Assert.Empty(mensagem.Bcc);
        Assert.False(mensagem.IsBodyHtml);
    }

    [Theory]
    [InlineData("maria.souza@email.com,terceiro@outra.com")]
    [InlineData("maria.souza@email.com; terceiro@outra.com")]
    [InlineData("maria.souza@email.com\r\nBcc: terceiro@outra.com")]
    [InlineData("Maria <maria.souza@email.com>")]
    public void BuildMessage_RejeitaListaDeDestinatarios(string destinatario)
    {
        var email = Valida with { Destinatario = destinatario };

        Assert.Throws<ArgumentException>(() =>
            SmtpEmailSender.BuildMessage("nao-responder@imobiliaria.local", email));
    }

    [Fact]
    public void BuildMessage_RejeitaRemetenteInvalido()
    {
        Assert.Throws<InvalidOperationException>(() =>
            SmtpEmailSender.BuildMessage("nao-responder@imobiliaria.local,terceiro@outra.com", Valida));
    }
}
