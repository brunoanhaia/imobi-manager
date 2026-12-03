using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ImobiManager.Api.Indices;

namespace ImobiManager.Api.Controllers;

/// <summary>
/// B7 — Índices para reajuste anual. IPCA via API pública do IBGE;
/// IGP-M permanece manual (a FGV não publica API aberta).
/// </summary>
[ApiController]
[Authorize(Roles = "Admin,Corretor")]
[Route("api/indices")]
public class IndicesController(IndiceService indices) : ControllerBase
{
    [HttpGet("ipca")]
    public async Task<IActionResult> Ipca()
        => Ok(await indices.ObterIpcaAcumuladoAsync());

    [HttpGet("igpm")]
    public IActionResult Igpm()
        => Problem(
            statusCode: 501,
            title: "IGP-M sem consulta automática",
            detail: "A FGV não disponibiliza API pública do IGP-M. Informe o percentual publicado e registre o reajuste normalmente.");
}
