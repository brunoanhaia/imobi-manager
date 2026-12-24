using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ImobiManager.Api.Notificacoes;

namespace ImobiManager.Api.Controllers;

/// <summary>
/// B4 — Notificações (e-mail de vencimento/atraso). O disparo diário é do Hangfire
/// (08:00); este endpoint permite rodar manualmente e ver o resultado.
/// </summary>
[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/notificacoes")]
public class NotificacoesController(NotificacaoService service) : ControllerBase
{
    /// <summary>Dispara a rodada de notificações agora (vencimentos 3 dias + atrasadas).</summary>
    [HttpPost("disparar")]
    public async Task<IActionResult> Disparar()
    {
        var (vencendo, atrasadas, enviadas, failedClaims) = await service.DispararDiarioAsync();
        if (failedClaims > 0)
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { vencendo, atrasadas, enviadas, failedClaims });
        return Ok(new { vencendo, atrasadas, enviadas, failedClaims });
    }
}
