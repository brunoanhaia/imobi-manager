using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ImobiManager.Api.Notificacoes;

/// <summary>
/// SMTP config. Ativo=false (default in dev/tests) only logs the dispatch.
/// TLS (STARTTLS) is always required by <see cref="SmtpEmailSender"/> — never plaintext.
/// </summary>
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
public class NotificacaoService(
    AppDbContext db, IOptions<SmtpOptions> smtp, IEmailSender emailSender, ILogger<NotificacaoService> logger)
{
    private sealed record Pendente(int MensalidadeId, NotificacaoTipo Tipo, NotificacaoEmail Email);

    public async Task<(int Vencendo, int Atrasadas, int Enviadas)> DispararDiarioAsync()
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

        var pendentes = new List<Pendente>();
        var destinatariosInvalidos = 0;
        foreach (var m in vencendo)
        {
            if (!Email.EnderecoUnicoValido(m.LocatarioEmail)) { destinatariosInvalidos++; continue; }
            pendentes.Add(new(m.Id, NotificacaoTipo.Vencimento, TemplateVencimento(
                m.LocatarioEmail!, m.LocatarioNome, m.Endereco!, m.Vencimento,
                m.ValorAluguel + m.ValorCondominio + m.ValorIptu)));
        }
        foreach (var m in atrasadas)
        {
            if (!Email.EnderecoUnicoValido(m.LocatarioEmail)) { destinatariosInvalidos++; continue; }
            pendentes.Add(new(m.Id, NotificacaoTipo.Atraso, TemplateAtraso(
                m.LocatarioEmail!, m.LocatarioNome, m.Endereco!, m.Vencimento,
                m.ValorAluguel + m.ValorCondominio + m.ValorIptu, hoje)));
        }
        if (destinatariosInvalidos > 0)
            logger.LogWarning("Skipped {Total} notifications with missing or invalid recipient address.", destinatariosInvalidos);

        // Idempotency: whatever was already delivered today (per mensalidade + tipo) is not resent.
        var jaEnviadas = (await db.NotificacoesEnviadas.AsNoTracking()
                .Where(n => n.Data == hoje)
                .Select(n => new { n.MensalidadeId, n.Tipo })
                .ToListAsync())
            .Select(n => (n.MensalidadeId, n.Tipo))
            .ToHashSet();
        var aEnviar = pendentes.Where(p => !jaEnviadas.Contains((p.MensalidadeId, p.Tipo))).ToList();

        var enviadas = await EnviarAsync(aEnviar, hoje);

        logger.LogInformation(
            "Notificações: {Vencendo} a vencer, {Atrasadas} atrasadas, {Enviadas} e-mails entregues.",
            vencendo.Count, atrasadas.Count, enviadas);

        return (vencendo.Count, atrasadas.Count, enviadas);
    }

    private async Task<int> EnviarAsync(IReadOnlyList<Pendente> pendentes, DateOnly hoje)
    {
        if (pendentes.Count == 0) return 0;

        if (!smtp.Value.Ativo)
        {
            logger.LogInformation("SMTP inactive — simulated dispatch of {Total} notifications.", pendentes.Count);
            return 0;
        }

        var enviadas = 0;
        foreach (var p in pendentes)
        {
            try
            {
                await emailSender.EnviarAsync(p.Email);
            }
            catch (Exception ex)
            {
                // Recipient address is PII: log only the mensalidade id. Failed ones stay unrecorded
                // so the next dispatch retries them.
                logger.LogError(ex, "Failed to send {Tipo} notification for mensalidade {MensalidadeId}.", p.Tipo, p.MensalidadeId);
                continue;
            }
            db.NotificacoesEnviadas.Add(new NotificacaoEnviada
            {
                MensalidadeId = p.MensalidadeId, Tipo = p.Tipo, Data = hoje,
            });
            enviadas++;
        }
        await db.SaveChangesAsync();
        return enviadas;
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
