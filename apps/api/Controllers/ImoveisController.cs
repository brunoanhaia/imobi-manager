using ImobiManager.Api.Common;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ImobiManager.Api.Controllers;

[ApiController]
[Authorize] // leitura liberada para todos os perfis; escrita restrita abaixo (RF-AUT-03)
[Route("api/imoveis")]
public class ImoveisController(ImovelService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<ImovelResumoDto>>> Listar(
        [FromQuery] string? search,
        [FromQuery] TipoImovel? tipo,
        [FromQuery] StatusImovel? status,
        [FromQuery] FinalidadeImovel? finalidade,
        [FromQuery] int? pagina,
        [FromQuery] int? tamanho)
        => Ok(await service.ListarAsync(search, tipo, status, finalidade, pagina, tamanho));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ImovelDto>> Obter(int id)
        => Ok(await service.ObterAsync(id));

    [HttpPost]
    [Authorize(Roles = "Admin,Corretor")]
    public async Task<ActionResult<ImovelDto>> Criar([FromBody] CreateUpdateImovelDto dto)
    {
        var imovel = await service.CriarAsync(dto);
        return CreatedAtAction(nameof(Obter), new { id = imovel.Id }, imovel);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin,Corretor")]
    public async Task<ActionResult<ImovelDto>> Atualizar(int id, [FromBody] CreateUpdateImovelDto dto)
        => Ok(await service.AtualizarAsync(id, dto));

    /// <summary>Upload de fotos (múltiplas por chamada). RNF-SEG-03: limites no pipeline.</summary>
    [HttpPost("{id:int}/fotos")]
    [RequestSizeLimit(64 * 1024 * 1024)]
    [Authorize(Roles = "Admin,Corretor")]
    public async Task<ActionResult<List<FotoDto>>> AdicionarFotos(
        int id, [FromForm] List<IFormFile> arquivos)
        => Ok(await service.AdicionarFotosAsync(id, arquivos));

    [HttpPut("{id:int}/fotos/{fotoId:int}/capa")]
    [Authorize(Roles = "Admin,Corretor")]
    public async Task<IActionResult> DefinirCapa(int id, int fotoId)
    {
        await service.DefinirCapaAsync(id, fotoId);
        return NoContent();
    }

    [HttpDelete("{id:int}/fotos/{fotoId:int}")]
    [Authorize(Roles = "Admin,Corretor")]
    public async Task<IActionResult> RemoverFoto(int id, int fotoId)
    {
        await service.RemoverFotoAsync(id, fotoId);
        return NoContent();
    }

    /// <summary>Conteúdo binário da foto (painel interno). Deterministic download name — never the upload's file name.</summary>
    [HttpGet("fotos/{fotoId:int}/arquivo")]
    public async Task<IActionResult> FotoArquivo(int fotoId, CancellationToken ct)
    {
        var (stream, contentType) = await service.ObterFotoAsync(fotoId, ct);
        return File(stream, contentType, $"foto-{fotoId}{FileSignature.ExtensionForContentType(contentType)}");
    }
}
