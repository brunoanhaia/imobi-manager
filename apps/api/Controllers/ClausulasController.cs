using ImobiManager.Api.Dtos;
using ImobiManager.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ImobiManager.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/clausulas")]
public class ClausulasController(ClausulaService service) : ControllerBase
{
    /// <summary>Biblioteca de cláusulas para o wizard de contratos.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ClausulaDto>>> Listar([FromQuery] bool somenteAtivas = false)
        => Ok(await service.ListarAsync(somenteAtivas));

    [HttpPost]
    [Authorize(Roles = "Admin")] // RF-AUT-03: biblioteca é gestão administrativa
    public async Task<ActionResult<ClausulaDto>> Criar([FromBody] CreateUpdateClausulaDto dto)
    {
        var clausula = await service.CriarAsync(dto);
        return CreatedAtAction(nameof(Listar), new { id = clausula.Id }, clausula);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ClausulaDto>> Atualizar(int id, [FromBody] CreateUpdateClausulaDto dto)
        => Ok(await service.AtualizarAsync(id, dto));
}
