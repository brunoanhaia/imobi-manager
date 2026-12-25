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
[Route("api/contratos")]
public class ContratosController(ContratoService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<ContratoResumoDto>>> Listar(
        [FromQuery] ContratoStatus? status,
        [FromQuery] string? search,
        [FromQuery] int? pagina,
        [FromQuery] int? tamanho)
        => Ok(await service.ListarAsync(status, search, pagina, tamanho));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ContratoDto>> Obter(int id)
        => Ok(await service.ObterAsync(id));

    /// <summary>RF-CONT-01/02/03: cria contrato; pendências documentais bloqueiam (400 com lista).</summary>
    [HttpPost]
    [Authorize(Roles = "Admin,Corretor")]
    public async Task<ActionResult<ContratoDto>> Criar([FromBody] CreateContratoDto dto)
    {
        var contrato = await service.CriarAsync(dto);
        return CreatedAtAction(nameof(Obter), new { id = contrato.Id }, contrato);
    }

    /// <summary>RF-CONT-05: PDF do contrato.</summary>
    [HttpGet("{id:int}/pdf")]
    [EnableRateLimiting("pdf")]
    public async Task<IActionResult> Pdf(int id)
    {
        var contrato = await service.ObterAsync(id);
        var bytes = service.GerarPdf(id);
        return File(bytes, "application/pdf", $"contrato-{contrato.Numero}.pdf");
    }

    /// <summary>RF-CONT-07: encerra (fim natural) ou rescinde (multa limitada).</summary>
    [HttpPost("{id:int}/encerrar")]
    [Authorize(Roles = "Admin,Corretor")]
    public async Task<ActionResult<EncerrarContratoResultDto>> Encerrar(int id, [FromBody] EncerrarContratoDto dto)
        => Ok(await service.EncerrarAsync(id, dto));

    /// <summary>RF-CONT-08: renovação com nova vigência (e valor opcional).</summary>
    [HttpPost("{id:int}/renovar")]
    [Authorize(Roles = "Admin,Corretor")]
    public async Task<ActionResult<ContratoDto>> Renovar(int id, [FromBody] RenovarContratoDto dto)
        => Ok(await service.RenovarAsync(id, dto));

    /// <summary>RF-CONT-09: reajuste com histórico auditável.</summary>
    [HttpPost("{id:int}/reajustar")]
    [Authorize(Roles = "Admin,Corretor")]
    public async Task<ActionResult<ReajusteResultadoDto>> Reajustar(int id, [FromBody] ReajustarContratoDto dto)
        => Ok(await service.ReajustarAsync(id, dto));
}
