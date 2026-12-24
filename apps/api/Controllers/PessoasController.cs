using ImobiManager.Api.Common;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ImobiManager.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/pessoas")]
public class PessoasController(PessoaService service, DocumentoService documentos) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<PessoaResumoDto>>> Listar(
        [FromQuery] string? search,
        [FromQuery] PapelPessoa? papel,
        [FromQuery] bool? ativo,
        [FromQuery] int? pagina,
        [FromQuery] int? tamanho)
        => Ok(await service.ListarAsync(search, papel, ativo, pagina, tamanho));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PessoaDto>> Obter(int id)
        => Ok(await service.ObterAsync(id));

    /// <summary>Checklist de análise cadastral da pessoa (RF-DOC-02).</summary>
    [HttpGet("{id:int}/checklist")]
    [Authorize(Roles = "Admin,Corretor")]
    public async Task<ActionResult<ChecklistDto>> Checklist(int id)
        => Ok(await documentos.ChecklistAsync(id));

    /// <summary>Histórico completo de documentos enviados pela pessoa.</summary>
    [HttpGet("{id:int}/documentos")]
    [Authorize(Roles = "Admin,Corretor")]
    public async Task<ActionResult<IReadOnlyList<DocumentoDto>>> Documentos(int id)
        => Ok(await documentos.ListarPorPessoaAsync(id));

    [HttpPost]
    [Authorize(Roles = "Admin,Corretor")]
    public async Task<ActionResult<PessoaDto>> Criar([FromBody] CreateUpdatePessoaDto dto)
    {
        var pessoa = await service.CriarAsync(dto);
        return CreatedAtAction(nameof(Obter), new { id = pessoa.Id }, pessoa);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin,Corretor")]
    public async Task<ActionResult<PessoaDto>> Atualizar(int id, [FromBody] CreateUpdatePessoaDto dto)
        => Ok(await service.AtualizarAsync(id, dto));

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin,Corretor")]
    public async Task<IActionResult> Desativar(int id)
    {
        await service.DesativarAsync(id);
        return NoContent();
    }
}
