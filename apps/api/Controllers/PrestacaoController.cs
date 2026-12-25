using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ImobiManager.Api.Services;

namespace ImobiManager.Api.Controllers;

/// <summary>B3 — Prestação de contas mensal ao proprietário (PDF).</summary>
[ApiController]
[Authorize(Roles = "Admin,Financeiro")]
[Route("api/prestacao")]
public class PrestacaoController(PrestacaoService service) : ControllerBase
{
    /// <summary>Gera o PDF da competência (competencia = dia 1 do mês) para o proprietário.</summary>
    [HttpGet]
    [EnableRateLimiting("pdf")]
    public async Task<IActionResult> Gerar(
        [FromQuery] DateOnly competencia,
        [FromQuery] int proprietarioId)
    {
        if (competencia.Day != 1)
            throw new ImobiManager.Api.Common.ValidationException("Informe a competência como o primeiro dia do mês.");

        var (pdf, nomeArquivo) = await service.GerarAsync(proprietarioId, competencia);
        return File(pdf, "application/pdf", nomeArquivo);
    }
}
