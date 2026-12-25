using ImobiManager.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Services;
using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Controllers;

/// <summary>B5 — Vistorias de entrada/saída (Admin/Corretor).</summary>
[ApiController]
[Authorize(Roles = "Admin,Corretor")]
[Route("api/contratos/{contratoId:int}/vistorias")]
public class VistoriasController(VistoriaService service) : ControllerBase
{
    private readonly VistoriaService _service = service;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<VistoriaDto>>> Listar(int contratoId)
        => Ok(await _service.ListarPorContratoAsync(contratoId));

    [HttpPost]
    public async Task<ActionResult<VistoriaDto>> Criar(int contratoId, [FromBody] CreateVistoriaDto dto)
    {
        var vistoria = await _service.CriarAsync(contratoId, dto);
        return CreatedAtAction(nameof(Listar), new { contratoId }, vistoria);
    }
}

[ApiController]
[Authorize(Roles = "Admin,Corretor")]
[Route("api/vistorias")]
public class VistoriasDetalheController(VistoriaService service) : ControllerBase
{
    private readonly VistoriaService _service = service;

    [HttpGet("{id:int}")]
    public async Task<ActionResult<VistoriaDto>> Obter(int id)
        => Ok(await _service.ObterAsync(id));

    /// <summary>Marcada como realizada; o laudo PDF pode ser gerado a qualquer momento.</summary>
    [HttpPut("{id:int}/realizada")]
    public async Task<ActionResult<VistoriaDto>> Realizar(int id, [FromBody] RealizarVistoriaDto dto)
        => Ok(await _service.RealizarAsync(id, dto));

    /// <summary>Anexa fotos ao laudo (JPG/PNG/WEBP, até 8 MB cada).</summary>
    [HttpPost("{id:int}/fotos")]
    [RequestSizeLimit(64 * 1024 * 1024)]
    public async Task<ActionResult<List<VistoriaFotoDto>>> AdicionarFotos(
        int id, [FromForm] List<IFormFile> arquivos)
        => Ok(await _service.AdicionarFotosAsync(id, arquivos));

    /// <summary>Laudo de vistoria em PDF.</summary>
    [HttpGet("{id:int}/pdf")]
    [EnableRateLimiting("pdf")]
    public async Task<IActionResult> Laudo(int id)
    {
        var vistoria = await _service.ObterAsync(id);
        var pdf = _service.GerarLaudo(id);
        var tipo = vistoria.Tipo == VistoriaTipo.Entrada ? "entrada" : "saida";
        return File(pdf, "application/pdf", $"laudo-vistoria-{tipo}-{vistoria.ContratoNumero}.pdf");
    }
}

[ApiController]
[Authorize(Roles = "Admin,Corretor")]
[Route("api/vistorias/fotos")]
public class VistoriaFotosController(VistoriaService service) : ControllerBase
{
    private readonly VistoriaService _service = service;

    /// <summary>Conteúdo binário da foto do laudo. Deterministic download name — never the upload's file name.</summary>
    [HttpGet("{fotoId:int}/arquivo")]
    public async Task<IActionResult> Foto(int fotoId, CancellationToken ct)
    {
        var (stream, contentType) = await _service.ObterFotoAsync(fotoId, ct);
        return File(stream, contentType, $"foto-{fotoId}{FileSignature.ExtensionForContentType(contentType)}");
    }
}
