using ImobiManager.Api.Common;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ImobiManager.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/mensalidades")]
public class MensalidadesController(FinanceiroService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<MensalidadeDto>>> Listar(
        [FromQuery] MensalidadeStatus? status,
        [FromQuery] DateOnly? competencia,
        [FromQuery] DateOnly? vencimentoDe,
        [FromQuery] DateOnly? vencimentoAte,
        [FromQuery] int? contratoId,
        [FromQuery] string? search,
        [FromQuery] int? pagina,
        [FromQuery] int? tamanho)
        => Ok(await service.ListarAsync(status, competencia, vencimentoDe, vencimentoAte, contratoId, search, pagina, tamanho));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<MensalidadeDto>> Obter(int id)
        => Ok(await service.ObterAsync(id));

    /// <summary>RF-FIN-02: baixa do pagamento (Admin/Financeiro).</summary>
    [HttpPost("{id:int}/baixar")]
    [Authorize(Roles = "Admin,Financeiro")]
    public async Task<ActionResult<MensalidadeDto>> Baixar(int id, [FromBody] BaixarMensalidadeDto dto)
        => Ok(await service.BaixarAsync(id, dto));

    /// <summary>RF-FIN-02: estorno da baixa (Admin/Financeiro).</summary>
    [HttpPost("{id:int}/estornar")]
    [Authorize(Roles = "Admin,Financeiro")]
    public async Task<ActionResult<MensalidadeDto>> Estornar(int id)
        => Ok(await service.EstornarAsync(id));

    /// <summary>RF-FIN-03: recibo em PDF (Admin/Financeiro).</summary>
    [HttpGet("{id:int}/recibo")]
    [EnableRateLimiting("pdf")]
    [Authorize(Roles = "Admin,Financeiro")]
    public async Task<IActionResult> Recibo(int id)
    {
        var mensalidade = await service.ObterAsync(id);
        var bytes = service.GerarRecibo(id);
        return File(bytes, "application/pdf",
            $"recibo-{mensalidade.ContratoNumero}-{mensalidade.Sequencia:00}.pdf");
    }
}
