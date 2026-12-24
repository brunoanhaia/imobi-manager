using System.Globalization;
using ImobiManager.Api.Common;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Feeds;
using ImobiManager.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace ImobiManager.Api.Controllers.PublicApi;

/// <summary>Valida o token da API pública (header X-Api-Token ou query ?token=).</summary>
public class PublicaTokenFilter(PublicaOptions opts) : IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var fornecido = context.HttpContext.Request.Query["token"].FirstOrDefault()
            ?? context.HttpContext.Request.Headers["X-Api-Token"].FirstOrDefault();

        if (string.IsNullOrEmpty(opts.Token) || fornecido != opts.Token)
        {
            context.Result = new UnauthorizedObjectResult(
                new { title = "Token de API inválido ou ausente.", status = 401 });
        }
    }
}

/// <summary>
/// API pública v1 (RF-APIPUB-01) — consumida pelo site (Fase 3) e pelos crawlers dos portais.
/// Sem dados internos: nada de proprietários, contratos, taxas ou documentos.
/// </summary>
[ApiController]
[Route("api/publica/v1")]
[AllowAnonymous]
[EnableRateLimiting("publica")]
[ServiceFilter(typeof(PublicaTokenFilter))]
public class ApiPublicaController(
    PublicaService publica,
    LeadService leads,
    FeedService feedService,
    IMemoryCache cache,
    IOptions<PublicaOptions> opts) : ControllerBase
{
    // Key built from the known action parameters only: the raw QueryString is never used,
    // so ?token=... is not stored in cache keys and unknown/random params can't inflate the cache.
    internal static string CacheKey(string sufixo, params object?[] partes) =>
        $"publica:{sufixo}:" + string.Join('|', partes.Select(Normalizar));

    private static string Normalizar(object? valor) => valor switch
    {
        null => "",
        string s => s.Trim(),
        decimal d => d.ToString("G29", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => valor.ToString() ?? ""
    };

    internal static MemoryCacheEntryOptions CacheEntry(int segundos) => new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(segundos),
        Size = 1 // required because the cache has a SizeLimit
    };

    /// <summary>Busca de imóveis para o site (RF-APIPUB-01).</summary>
    [HttpGet("imoveis")]
    public async Task<ActionResult<PagedResult<PublicImovelResumoDto>>> Imoveis(
        [FromQuery] string? search,
        [FromQuery] Domain.TipoImovel? tipo,
        [FromQuery] Domain.FinalidadeImovel? finalidade,
        [FromQuery] decimal? valorAluguelDe,
        [FromQuery] decimal? valorAluguelAte,
        [FromQuery] decimal? valorVendaDe,
        [FromQuery] decimal? valorVendaAte,
        [FromQuery] int? quartosMin,
        [FromQuery] int? pagina,
        [FromQuery] int? tamanho)
    {
        var chave = CacheKey("imoveis",
            search, tipo, finalidade, valorAluguelDe, valorAluguelAte, valorVendaDe, valorVendaAte,
            quartosMin, pagina, tamanho);
        if (cache.TryGetValue(chave, out PagedResult<PublicImovelResumoDto>? cached)) return Ok(cached);

        var resultado = await publica.ListarAsync(
            search, tipo, finalidade, valorAluguelDe, valorAluguelAte, valorVendaDe, valorVendaAte,
            quartosMin, pagina, tamanho);
        cache.Set(chave, resultado, CacheEntry(opts.Value.CacheSegundos));
        return Ok(resultado);
    }

    /// <summary>Ficha completa do imóvel publicado. FotoIds são resolvidos pelo site via /fotos/{id}.</summary>
    [HttpGet("imoveis/{id:int}")]
    public async Task<ActionResult<PublicImovelDto>> Imovel(int id)
    {
        var chave = CacheKey($"imovel:{id}");
        if (cache.TryGetValue(chave, out PublicImovelDto? cached)) return Ok(cached);

        var dto = await publica.ObterAsync(id);
        cache.Set(chave, dto, CacheEntry(opts.Value.CacheSegundos));
        return Ok(dto);
    }

    /// <summary>Foto pública (usada pelo site e pelos feeds dos portais).</summary>
    [HttpGet("fotos/{fotoId:int}")]
    public async Task<IActionResult> Foto(int fotoId)
    {
        var (stream, contentType, publicavel) = await publica.ObterFotoPublicaAsync(fotoId);
        if (!publicavel) throw new NotFoundException("Foto não disponível publicamente.");
        return File(stream, contentType);
    }

    /// <summary>Feed XML padrão VRSync (RF-PORT-01): zap (Zap+VivaReal) ou olx.</summary>
    [HttpGet("feeds/{portal}")]
    public async Task<IActionResult> Feed(string portal)
    {
        var xml = await feedService.GerarAsync(portal);
        return Content(xml, "application/xml; charset=utf-8");
    }

    /// <summary>Formulário de interesse do site → lead com origem rastreável (RF-LEAD-01).</summary>
    [HttpPost("leads")]
    public async Task<ActionResult<LeadDto>> Lead([FromBody] CreateLeadPublicoDto dto)
    {
        if (dto.ImovelId.HasValue && !await publica.ImovelPublicadoAsync(dto.ImovelId.Value))
            throw new ValidationException("Imóvel não está publicado para contato.");

        var lead = await leads.CriarPublicoAsync(dto);
        return CreatedAtAction(nameof(Lead), new { id = lead.Id }, lead);
    }
}

