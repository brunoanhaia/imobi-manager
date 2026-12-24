using Hangfire;
using ImobiManager.Api.Notificacoes;
using ImobiManager.Api.Services;

namespace ImobiManager.Api.Jobs;

/// <summary>Jobs agendados (RF-FIN-05) — Hangfire armazenado no próprio PostgreSQL.</summary>
public class HangfireJobs(
    FinanceiroService financeiro,
    ContratoService contratos,
    NotificacaoService notificacoes,
    ILogger<HangfireJobs> logger)
{
    [DisableConcurrentExecution(300)]
    public async Task MarcarMensalidadesAtrasadasAsync()
    {
        var afetadas = await financeiro.MarcarAtrasadasAsync();
        logger.LogInformation("Mensalidades marcadas como atrasadas: {Total}", afetadas);
    }

    [DisableConcurrentExecution(300)]
    public async Task EncerrarContratosExpiradosAsync()
    {
        var encerrados = await contratos.EncerrarContratosExpiradosAsync();
        logger.LogInformation("Contratos encerrados por vigência esgotada: {Total}", encerrados);
    }

    /// <summary>B4 — lembretes de vencimento e avisos de atraso por e-mail.</summary>
    [DisableConcurrentExecution(300)]
    public async Task NotificarVencimentosEAtrasosAsync()
    {
        var (_, _, _, failedClaims) = await notificacoes.DispararDiarioAsync();
        if (failedClaims > 0)
            throw new InvalidOperationException(
                $"Notification dispatch left {failedClaims} claim(s) unreleased.");
    }
}
