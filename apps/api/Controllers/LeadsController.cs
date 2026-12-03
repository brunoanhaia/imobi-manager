using ImobiManager.Api.Common;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ImobiManager.Api.Controllers;

/// <summary>Pipeline de leads (RF-LEAD-01) — gestão interna (Admin/Corretor).</summary>
[ApiController]
[Authorize(Roles = "Admin,Corretor")]
[Route("api/leads")]
public class LeadsController(LeadService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<LeadResumoDto>>> Listar(
        [FromQuery] LeadStatus? status,
        [FromQuery] LeadOrigem? origem,
        [FromQuery] string? search,
        [FromQuery] int? pagina,
        [FromQuery] int? tamanho)
        => Ok(await service.ListarAsync(status, origem, search, pagina, tamanho));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<LeadDto>> Obter(int id)
        => Ok(await service.ObterAsync(id));

    /// <summary>Registro manual de lead (ex.: contato por WhatsApp ou portal sem integração).</summary>
    [HttpPost]
    public async Task<ActionResult<LeadDto>> Criar([FromBody] CreateLeadManualDto dto)
    {
        var lead = await service.CriarManualAsync(dto);
        return CreatedAtAction(nameof(Obter), new { id = lead.Id }, lead);
    }

    /// <summary>Status e corretor responsável — mudanças registradas no histórico.</summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<LeadDto>> Atualizar(int id, [FromBody] UpdateLeadDto dto)
        => Ok(await service.AtualizarAsync(id, dto));

    /// <summary>Interação de atendimento (movimenta lead novo para "Em atendimento").</summary>
    [HttpPost("{id:int}/interacoes")]
    public async Task<ActionResult<LeadDto>> Interacao(int id, [FromBody] CreateInteracaoDto dto)
        => Ok(await service.AdicionarInteracaoAsync(id, dto));

    /// <summary>Corretores/admins ativos para seleção de responsável.</summary>
    [HttpGet("corretores")]
    public async Task<ActionResult<IReadOnlyList<object>>> Corretores()
    {
        var corretores = await service.ListarCorretoresAsync();
        return Ok(corretores.Select(c => new { id = c.Id, nome = c.Nome }).ToList());
    }
}
