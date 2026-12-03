using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ImobiManager.Api.Ocr;

/// <summary>
/// B8 — Configuração do provedor de OCR (pré-preenchimento de cadastro a partir de
/// documentos). Inativo por padrão: sem provedor real não inventamos dados — o
/// endpoint responde 501 com instrução clara.
/// </summary>
public class OcrOptions
{
    public bool Ativo { get; set; } = false;
    /// <summary>Ex.: "GoogleVision", "Azure", "Tesseract" — ativação aguarda escolha de provedor/credenciais.</summary>
    public string Provedor { get; set; } = string.Empty;
    public string Endpoint { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
}

/// <summary>Resultado de uma leitura OCR (nunca confirmado automaticamente — o analista valida).</summary>
public record OcrResultadoDto(string TextoExtraido, string Fonte);

public class OcrService(AppDbContext db, IOptions<OcrOptions> opts)
{
    /// <summary>
    /// Extrai texto do documento. Sem provedor configurado → 501 (nada é inferido).
    /// Com provedor configurado mas não integrado → 501 com o nome, até implementação.
    /// </summary>
    public Task<OcrResultadoDto> ExtrairAsync(int documentoId)
    {
        var opcoes = opts.Value;

        if (!opcoes.Ativo || string.IsNullOrWhiteSpace(opcoes.Provedor))
            throw new AppException(501,
                "OCR não configurado — digite os dados manualmente ou defina Ocr:Ativo e Ocr:Provedor. " +
                "A ativação aguarda escolha de provedor e credenciais.");

        // Quando o provedor for escolhido, a integração concreta entra aqui,
        // sempre com confirmação humana do resultado (nunca sobrescreve o cadastro).
        throw new AppException(501,
            $"Provedor de OCR '{opcoes.Provedor}' configurado, mas a integração ainda não foi implementada.");
    }
}
