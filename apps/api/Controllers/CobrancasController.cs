using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ImobiManager.Api.Boletos;
using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Controllers;

/// <summary>
/// B2 — Emissão de cobrança (boleto/PIX) por mensalidade. Com o gateway inativo
/// a emissão é SIMULADA (determinística e registrada como tal).
/// </summary>
[ApiController]
[Authorize(Roles = "Admin,Financeiro")]
[Route("api/mensalidades/{mensalidadeId:int}")]
public class CobrancasController(CobrancaService service) : ControllerBase
{
    /// <summary>Emite boleto ou PIX para a mensalidade (pendente/atrasada).</summary>
    [HttpPost("cobranca")]
    public async Task<IActionResult> Emitir(int mensalidadeId, [FromBody] EmitirCobrancaDto dto)
    {
        var cobranca = await service.EmitirAsync(mensalidadeId, dto.Via);
        return Ok(new
        {
            id = cobranca.Id,
            via = cobranca.Via.ToString().ToLowerInvariant(),
            valor = cobranca.Valor,
            vencimento = cobranca.Vencimento,
            linhaDigitavel = cobranca.LinhaDigitavel,
            pixCopiaECola = cobranca.PixCopiaECola,
            simulada = cobranca.Simulada,
            provedor = cobranca.Provedor,
            observacao = cobranca.Observacao,
        });
    }

    /// <summary>Histórico de cobranças da mensalidade.</summary>
    [HttpGet("cobrancas")]
    public async Task<IActionResult> Listar(int mensalidadeId)
        => Ok(await service.ListarPorMensalidadeAsync(mensalidadeId));
}

public record EmitirCobrancaDto([EnumDataType(typeof(CobrancaVia))] CobrancaVia Via);
