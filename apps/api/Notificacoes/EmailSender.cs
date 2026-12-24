using System.Net;
using System.Net.Mail;
using ImobiManager.Api.Common;
using Microsoft.Extensions.Options;

namespace ImobiManager.Api.Notificacoes;

/// <summary>Outbound e-mail transport.</summary>
public interface IEmailSender
{
    /// <summary>Sends one message over SMTP (TLS required). Throws on failure.</summary>
    Task EnviarAsync(NotificacaoEmail email, CancellationToken ct = default);
}

/// <summary>
/// Sends through SMTP with mandatory STARTTLS — credentials are never sent in plaintext,
/// port 25 included.
/// </summary>
public class SmtpEmailSender(IOptions<SmtpOptions> smtp) : IEmailSender
{
    /// <summary>
    /// Builds the message. Both addresses are validated as a single bare address, so a comma
    /// in a stored e-mail can never fan a notification out to third parties.
    /// </summary>
    public static MailMessage BuildMessage(string remetente, NotificacaoEmail email)
    {
        if (!Email.EnderecoUnicoValido(remetente))
            throw new InvalidOperationException("Smtp:Remetente must be a single valid e-mail address.");
        if (!Email.EnderecoUnicoValido(email.Destinatario))
            throw new ArgumentException("Recipient must be a single valid e-mail address.", nameof(email));

        return new MailMessage(remetente, email.Destinatario, email.Assunto, email.Corpo)
        {
            IsBodyHtml = false,
        };
    }

    public async Task EnviarAsync(NotificacaoEmail email, CancellationToken ct = default)
    {
        var opts = smtp.Value;
        using var mensagem = BuildMessage(opts.Remetente, email);
        using var cliente = new SmtpClient(opts.Host, opts.Porta)
        {
            // ponytail: BCL SmtpClient — STARTTLS always, but one TCP+TLS handshake per message
            // (.NET Core has no batch overload). Swap for MailKit (one async session per batch)
            // once a new NuGet dependency is approved.
            EnableSsl = true,
            Credentials = new NetworkCredential(opts.Usuario, opts.Senha),
        };
        await cliente.SendMailAsync(mensagem, ct);
    }
}
