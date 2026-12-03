using ImobiManager.Api.Common;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ImobiManager.Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin")] // RF-AUT-03: gestão de usuários é exclusiva do Admin
[Route("api/usuarios")]
public class UsuariosController(UsuarioService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UsuarioDto>>> Listar()
        => Ok(await service.ListarAsync());

    [HttpPost]
    public async Task<ActionResult<UsuarioDto>> Criar([FromBody] CreateUsuarioDto dto)
    {
        var usuario = await service.CriarAsync(dto);
        return CreatedAtAction(nameof(Listar), new { id = usuario.Id }, usuario);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<UsuarioDto>> Atualizar(int id, [FromBody] UpdateUsuarioDto dto)
        => Ok(await service.AtualizarAsync(id, dto));

    [HttpPut("{id:int}/senha")]
    public async Task<IActionResult> TrocarSenha(int id, [FromBody] TrocarSenhaDto dto)
    {
        await service.TrocarSenhaAsync(id, dto);
        return NoContent();
    }
}
