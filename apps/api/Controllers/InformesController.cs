using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ImobiManager.Api.Services;

namespace ImobiManager.Api.Controllers;

/// <summary>
/// B1 — Informe de rendimentos ao locador (ano-calendário), em PDF.
/// O arquivo DIMOB (layout fiscal oficial) segue pendente de validação com o contador.
/// </summary>
[ApiController]
[Authorize(Roles = "Admin,Financeiro")]
[Route("api/informes")]
public class InformesController(InformeService service) : ControllerBase
{
    /// <summary>Gera o informe de rendimentos do proprietário para o ano-calendário.</summary>
    [HttpGet]
    [EnableRateLimiting("pdf")]
    public async Task<IActionResult> Gerar([FromQuery] int proprietarioId, [FromQuery] int ano)
    {
        var (pdf, nomeArquivo) = await service.GerarAsync(proprietarioId, ano);
        return File(pdf, "application/pdf", nomeArquivo);
    }
}
