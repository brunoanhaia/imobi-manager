using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Ocr;
using ImobiManager.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ImobiManager.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/documentos")]
public class DocumentosController(DocumentoService service, AppDbContext db, OcrService ocr) : ControllerBase
{
    /// <summary>Upload de documento (RF-DOC-03). Multipart com arquivo + tipo + validade opcional.</summary>
    [HttpPost("pessoa/{pessoaId:int}")]
    [Authorize(Roles = "Admin,Corretor")]
    [RequestSizeLimit(16 * 1024 * 1024)]
    public async Task<ActionResult<DocumentoDto>> Enviar(
        int pessoaId,
        [FromForm] IFormFile arquivo,
        [FromForm] DocumentoTipo tipo,
        [FromForm] DateOnly? validade)
        => Ok(await service.EnviarAsync(pessoaId, tipo, validade, arquivo));

    [HttpGet("{id:int}")]
    [Authorize(Roles = "Admin,Corretor")]
    public async Task<ActionResult<DocumentoDto>> Obter(int id)
        => Ok(await service.ObterAsync(id));

    /// <summary>Análise: aprova ou rejeita o documento (RF-DOC-04).</summary>
    [HttpPut("{id:int}/analisar")]
    [Authorize(Roles = "Admin,Corretor")]
    public async Task<ActionResult<DocumentoDto>> Analisar(int id, [FromBody] AnaliseDocumentoDto dto)
        => Ok(await service.AnalisarAsync(id, dto));

    /// <summary>
    /// B8 — OCR do documento para pré-preenchimento. Sem provedor configurado → 501
    /// honesto (nenhum dado é inventado); o upload manual continua sendo o fluxo.
    /// </summary>
    [HttpPost("{id:int}/ocr")]
    [Authorize(Roles = "Admin,Corretor")]
    public async Task<IActionResult> Ocr(int id)
    {
        if (!await db.Documentos.AsNoTracking().AnyAsync(d => d.Id == id))
            throw new NotFoundException("Documento não encontrado.");

        var resultado = await ocr.ExtrairAsync(id);
        return Ok(resultado);
    }

    /// <summary>Download com trilha de auditoria LGPD (RF-DOC-06).</summary>
    [HttpGet("{id:int}/download")]
    [Authorize(Roles = "Admin,Corretor")]
    public async Task<IActionResult> Download(int id)
    {
        var (stream, contentType, _) = await service.BaixarAsync(id);

        // RNF-SEG-03: nome determinístico — nunca reflete o nome original do upload.
        var extensao = contentType switch
        {
            "application/pdf" => ".pdf",
            "image/png" => ".png",
            "image/jpeg" => ".jpg",
            _ => string.Empty
        };
        return File(stream, contentType, $"documento-{id}{extensao}");
    }
}
