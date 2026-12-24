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
[ServiceFilter(typeof(PublicaTokenFilter))]
public class ApiPublicaController(
    PublicaService publica,
    LeadService leads,
    FeedService feedService,
    IMemoryCache cache,
    IOptions<PublicaOptions> opts) : ControllerBase
{
    private string CacheKey(string sufixo) =>
        $"publica:{sufixo}:{Request.QueryString}";

    /// <summary>Busca de imóveis para o site (RF-APIPUB-01).</summary>
    [HttpGet("imoveis")]
    [EnableRateLimiting("publica")]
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
        var chave = CacheKey("imoveis");
        if (cache.TryGetValue(chave, out PagedResult<PublicImovelResumoDto>? cached)) return Ok(cached);

        var resultado = await publica.ListarAsync(
            search, tipo, finalidade, valorAluguelDe, valorAluguelAte, valorVendaDe, valorVendaAte,
            quartosMin, pagina, tamanho);
        cache.Set(chave, resultado, TimeSpan.FromSeconds(opts.Value.CacheSegundos));
        return Ok(resultado);
    }

    /// <summary>Ficha completa do imóvel publicado. FotoIds são resolvidos pelo site via /fotos/{id}.</summary>
    [HttpGet("imoveis/{id:int}")]
    [EnableRateLimiting("publica")]
    public async Task<ActionResult<PublicImovelDto>> Imovel(int id)
    {
        var chave = CacheKey($"imovel:{id}");
        if (cache.TryGetValue(chave, out PublicImovelDto? cached)) return Ok(cached);

        var dto = await publica.ObterAsync(id);
        cache.Set(chave, dto, TimeSpan.FromSeconds(opts.Value.CacheSegundos));
        return Ok(dto);
    }

    /// <summary>Foto pública (usada pelo site e pelos feeds dos portais).</summary>
    [HttpGet("fotos/{fotoId:int}")]
    [EnableRateLimiting("publica")]
    public async Task<IActionResult> Foto(int fotoId)
    {
        var (stream, contentType, publicavel) = await publica.ObterFotoPublicaAsync(fotoId);
        if (!publicavel) throw new NotFoundException("Foto não disponível publicamente.");
        return File(stream, contentType);
    }

    /// <summary>Feed XML padrão VRSync (RF-PORT-01): zap (Zap+VivaReal) ou olx.</summary>
    [HttpGet("feeds/{portal}")]
    [EnableRateLimiting("feeds")]
    public async Task<IActionResult> Feed(string portal)
    {
        var xml = await feedService.GerarAsync(portal);
        return Content(xml, "application/xml; charset=utf-8");
    }

    /// <summary>Formulário de interesse do site → lead com origem rastreável (RF-LEAD-01).</summary>
    [HttpPost("leads")]
    [EnableRateLimiting("leads")]
    public async Task<ActionResult<LeadDto>> Lead([FromBody] CreateLeadPublicoDto dto)
    {
        if (dto.ImovelId.HasValue && !await publica.ImovelPublicadoAsync(dto.ImovelId.Value))
            throw new ValidationException("Imóvel não está publicado para contato.");

        var lead = await leads.CriarPublicoAsync(dto);
        return CreatedAtAction(nameof(Lead), new { id = lead.Id }, lead);
    }
}

