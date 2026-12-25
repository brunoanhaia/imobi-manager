using System.Net;
using System.Net.Mail;
using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace ImobiManager.Api.Notificacoes;

/// <summary>SMTP configurável. Ativo=false (padrão em dev/testes) apenas registra o disparo.</summary>
public class SmtpOptions
{
    public bool Ativo { get; set; } = false;
    public string Host { get; set; } = string.Empty;
    public int Porta { get; set; } = 587;
    public string Usuario { get; set; } = string.Empty;
    public string Senha { get; set; } = string.Empty;
    public string Remetente { get; set; } = "nao-responder@imobiliaria.local";
}

/// <summary>E-mail pronto para envio (templates puros, testáveis).</summary>
public record NotificacaoEmail(string Destinatario, string Assunto, string Corpo);

/// <summary>
/// B4 — Notificações de vencimento (3 dias) e atraso (com encargos moratórios),
/// disparadas diariamente pelo Hangfire (08:00) ou manualmente pela equipe.
/// </summary>
public class NotificacaoService(AppDbContext db, IOptions<SmtpOptions> smtp, ILogger<NotificacaoService> logger)
{
    public async Task<(int Vencendo, int Atrasadas, int Enviadas, int FailedClaims)> DispararDiarioAsync()
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var limite = hoje.AddDays(3);

        var mensalidades = await db.Mensalidades.AsNoTracking()
            .Where(m => m.Contrato!.Status == ContratoStatus.Ativo
                && (m.Status == MensalidadeStatus.Pendente || m.Status == MensalidadeStatus.Atrasado)
                && ((m.Status == MensalidadeStatus.Pendente && m.Vencimento >= hoje && m.Vencimento <= limite)
                    || m.Status == MensalidadeStatus.Atrasado))
            .Select(m => new
            {
                m.Id, m.Vencimento, m.Status, m.ValorAluguel, m.ValorCondominio, m.ValorIptu,
                LocatarioNome = m.Contrato!.Partes!
                    .Where(p => p.Papel == PartePapel.Locatario)
                    .Select(p => p.Pessoa!.Nome).FirstOrDefault() ?? "—",
                LocatarioEmail = m.Contrato.Partes!
                    .Where(p => p.Papel == PartePapel.Locatario && p.Pessoa!.Email != null)
                    .Select(p => p.Pessoa!.Email).FirstOrDefault(),
                Endereco = m.Contrato.Imovel!.Logradouro + ", " + m.Contrato.Imovel.Numero,
                Numero = m.Contrato.Numero,
            })
            .ToListAsync();

        var vencendo = mensalidades.Where(m => m.Status == MensalidadeStatus.Pendente).ToList();
        var atrasadas = mensalidades.Where(m => m.Status == MensalidadeStatus.Atrasado).ToList();

        var deliveredToday = (await db.NotificationLogs.AsNoTracking()
                .Where(l => l.Date == hoje)
                .Select(l => new { l.MensalidadeId, l.Type })
                .ToListAsync())
            .Select(l => (l.MensalidadeId, l.Type))
            .ToHashSet();

        var enviadas = 0;
        var failedClaims = 0;

        foreach (var m in vencendo.Where(m => EmailValidator.IsSingleAddress(m.LocatarioEmail)))
        {
            if (deliveredToday.Contains((m.Id, NotificationType.Vencimento))) continue;
            var claim = await TryClaimAsync(m.Id, NotificationType.Vencimento, hoje);
            if (claim is null) continue;
            var email = TemplateVencimento(m.LocatarioEmail!, m.LocatarioNome, m.Endereco!,
                m.Vencimento, m.ValorAluguel + m.ValorCondominio + m.ValorIptu);
            if (await EnviarAsync(email))
                enviadas++;
            else if (!await ReleaseClaimAsync(claim))
                failedClaims++;
        }

        foreach (var m in atrasadas.Where(m => EmailValidator.IsSingleAddress(m.LocatarioEmail)))
        {
            if (deliveredToday.Contains((m.Id, NotificationType.Atraso))) continue;
            var claim = await TryClaimAsync(m.Id, NotificationType.Atraso, hoje);
            if (claim is null) continue;
            var email = TemplateAtraso(m.LocatarioEmail!, m.LocatarioNome, m.Endereco!,
                m.Vencimento, m.ValorAluguel + m.ValorCondominio + m.ValorIptu, hoje);
            if (await EnviarAsync(email))
                enviadas++;
            else if (!await ReleaseClaimAsync(claim))
                failedClaims++;
        }

        logger.LogInformation(
            "Notificações: {Vencendo} a vencer, {Atrasadas} atrasadas, {Enviadas} e-mails entregues.",
            vencendo.Count, atrasadas.Count, enviadas);

        return (vencendo.Count, atrasadas.Count, enviadas, failedClaims);
    }

    internal async Task<NotificationLog?> TryClaimAsync(int mensalidadeId, NotificationType type, DateOnly date)
    {
        var log = new NotificationLog { MensalidadeId = mensalidadeId, Type = type, Date = date };
        db.NotificationLogs.Add(log);
        try
        {
            await db.SaveChangesAsync();
            return log;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "IX_notification_logs_MensalidadeId_Type_Date"
        })
        {
            db.Entry(log).State = EntityState.Detached;
            return null;
        }
    }

    // ponytail: claim-before-send is at-most-once; a crash after the claim skips that notice until the next day.
    internal async Task<bool> ReleaseClaimAsync(NotificationLog log)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            db.NotificationLogs.Remove(log);
            try
            {
                await db.SaveChangesAsync();
                return true;
            }
            catch (Exception ex)
            {
                db.Entry(log).State = EntityState.Detached;
                if (attempt == 1)
                    logger.LogError(ex, "Falha ao liberar claim de notificação {NotificationLogId}.", log.Id);
            }
        }
        return false;
    }

    private async Task<bool> EnviarAsync(NotificacaoEmail email)
    {
        if (!EmailValidator.IsSingleAddress(email.Destinatario))
        {
            logger.LogWarning("Notificação ignorada: destinatário inválido.");
            return false;
        }

        var opts = smtp.Value;
        if (!opts.Ativo)
        {
            logger.LogInformation("SMTP inativo — simulação: '{Assunto}'", email.Assunto);
            return false;
        }

        try
        {
            // ponytail: SmtpClient kept to avoid adding MailKit; TLS is mandatory on every port.
            using var cliente = new SmtpClient(opts.Host, opts.Porta)
            {
                Credentials = new NetworkCredential(opts.Usuario, opts.Senha),
                EnableSsl = true,
            };
            using var mensagem = new MailMessage(opts.Remetente, email.Destinatario, email.Assunto, email.Corpo)
            {
                IsBodyHtml = false,
            };
            await cliente.SendMailAsync(mensagem);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Falha ao enviar notificação '{Assunto}'", email.Assunto);
            return false;
        }
    }

    // -------------------------------------------------------------- templates (puros, testáveis)

    public static NotificacaoEmail TemplateVencimento(
        string destinatario, string nome, string endereco, DateOnly vencimento, decimal valorTotal)
    {
        var assunto = $"Lembrete: aluguel vence em {vencimento:dd/MM/yyyy}";
        var corpo =
            $"Olá, {nome}!\n\n" +
            $"Este é um lembrete de que o aluguel do imóvel em {endereco} vence em {vencimento:dd/MM/yyyy}.\n" +
            $"Valor total (aluguel + encargos): {Formato.Brl(valorTotal)}.\n\n" +
            "Se já tiver efetuado o pagamento, desconsidere esta mensagem.\n\n" +
            "Atenciosamente,\nAdministração de locação";
        return new NotificacaoEmail(destinatario, assunto, corpo);
    }

    public static NotificacaoEmail TemplateAtraso(
        string destinatario, string nome, string endereco, DateOnly vencimento, decimal valorTotal, DateOnly hoje)
    {
        var (_, multa, juros) = Mora.Calcular(vencimento, valorTotal, hoje);
        var dias = Mora.DiasAtraso(vencimento, hoje);

        var assunto = $"Aviso: aluguel em atraso desde {vencimento:dd/MM/yyyy}";
        var corpo =
            $"Olá, {nome}!\n\n" +
            $"Identificamos que o aluguel do imóvel em {endereco}, com vencimento em {vencimento:dd/MM/yyyy}, " +
            $"permanece em aberto há {dias} dia(s).\n\n" +
            $"Valor original: {Formato.Brl(valorTotal)}\n" +
            $"Multa moratória (10%): {Formato.Brl(multa)}\n" +
            $"Juros de mora (1%/mês pro rata die, {dias} dias): {Formato.Brl(juros)}\n" +
            $"Total devido: {Formato.Brl(valorTotal + multa + juros)}\n\n" +
            "Regularize o quanto antes para evitar cobranças adicionais. Em caso de dúvida, fale com nossa equipe.\n\n" +
            "Atenciosamente,\nAdministração de locação";
        return new NotificacaoEmail(destinatario, assunto, corpo);
    }
}
