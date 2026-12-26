using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using ImobiManager.Api.Common;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Feeds;
using ImobiManager.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace ImobiManager.Api.Controllers.PublicApi;

/// <summary>Escopo do token aceito em cada endpoint da API pública.</summary>
public enum PublicaEscopo
{
    /// <summary>Token do site — somente via header X-Api-Token (nunca em query string).</summary>
    Site,
    /// <summary>Token dos feeds dos portais — via header ou query ?token=.</summary>
    Feeds,
    /// <summary>Foto pública: token do site (header) ou dos feeds (header/query).</summary>
    Qualquer
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class PublicaEscopoAttribute(PublicaEscopo escopo) : Attribute
{
    public PublicaEscopo Escopo { get; } = escopo;
}

/// <summary>Valida o token da API pública conforme o escopo do endpoint, em tempo constante.</summary>
public class PublicaTokenFilter(PublicaOptions opts) : IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var req = context.HttpContext.Request;
        var escopo = context.ActionDescriptor.EndpointMetadata.OfType<PublicaEscopoAttribute>()
                         .LastOrDefault()?.Escopo
                     ?? (context.ActionDescriptor as ControllerActionDescriptor)?.MethodInfo
                         .GetCustomAttribute<PublicaEscopoAttribute>()?.Escopo
                     ?? PublicaEscopo.Site;
        var header = req.Headers["X-Api-Token"].FirstOrDefault();
        var query = req.Query["token"].FirstOrDefault();

        var autorizado = escopo switch
        {
            PublicaEscopo.Feeds => Igual(header, opts.TokenFeeds) || Igual(query, opts.TokenFeeds),
            PublicaEscopo.Qualquer => Igual(header, opts.Token) || Igual(header, opts.TokenFeeds)
                                      || Igual(query, opts.TokenFeeds),
            _ => Igual(header, opts.Token),
        };

        if (!autorizado)
        {
            context.Result = new UnauthorizedObjectResult(
                new { title = "Token de API inválido ou ausente.", status = 401 });
        }
    }

    /// <summary>Comparação em tempo constante: não vaza prefixo do token por diferença de tempo.</summary>
    private static bool Igual(string? fornecido, string esperado)
    {
        if (string.IsNullOrEmpty(fornecido) || string.IsNullOrEmpty(esperado)) return false;
        var a = Encoding.UTF8.GetBytes(fornecido);
        var b = Encoding.UTF8.GetBytes(esperado);
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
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
    private static string CacheValue(decimal? value) =>
        value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    private MemoryCacheEntryOptions CacheOptions() => new()
    {
        Size = 1,
        AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(opts.Value.CacheSegundos)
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
        var chave = string.Join('|',
            "publica:imoveis",
            (search ?? string.Empty).Trim().ToLowerInvariant(),
            tipo?.ToString() ?? string.Empty,
            finalidade?.ToString() ?? string.Empty,
            CacheValue(valorAluguelDe),
            CacheValue(valorAluguelAte),
            CacheValue(valorVendaDe),
            CacheValue(valorVendaAte),
            quartosMin?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            pagina?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            tamanho?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
        if (cache.TryGetValue(chave, out PagedResult<PublicImovelResumoDto>? cached)) return Ok(cached);

        var resultado = await publica.ListarAsync(
            search, tipo, finalidade, valorAluguelDe, valorAluguelAte, valorVendaDe, valorVendaAte,
            quartosMin, pagina, tamanho);
        cache.Set(chave, resultado, CacheOptions());
        return Ok(resultado);
    }

    /// <summary>Ficha completa do imóvel publicado. FotoIds são resolvidos pelo site via /fotos/{id}.</summary>
    [HttpGet("imoveis/{id:int}")]
    public async Task<ActionResult<PublicImovelDto>> Imovel(int id)
    {
        var chave = $"publica:imovel:{id}";
        if (cache.TryGetValue(chave, out PublicImovelDto? cached)) return Ok(cached);

        var dto = await publica.ObterAsync(id);
        cache.Set(chave, dto, CacheOptions());
        return Ok(dto);
    }

    /// <summary>Foto pública (usada pelo site e pelos feeds dos portais).</summary>
    [PublicaEscopo(PublicaEscopo.Qualquer)]
    [HttpGet("fotos/{fotoId:int}")]
    public async Task<IActionResult> Foto(int fotoId, CancellationToken ct)
    {
        var (stream, contentType, publicavel) = await publica.ObterFotoPublicaAsync(fotoId, ct);
        if (!publicavel) throw new NotFoundException("Foto não disponível publicamente.");
        return File(stream, contentType);
    }

    /// <summary>Feed XML padrão VRSync (RF-PORT-01): zap (Zap+VivaReal) ou olx.</summary>
    [PublicaEscopo(PublicaEscopo.Feeds)]
    [HttpGet("feeds/{portal}")]
    [EnableRateLimiting("publica-feed")]
    public async Task<IActionResult> Feed(string portal)
    {
        var xml = await feedService.GerarAsync(portal);
        return Content(xml, "application/xml; charset=utf-8");
    }

    /// <summary>Formulário de interesse do site → lead com origem rastreável (RF-LEAD-01).</summary>
    [HttpPost("leads")]
    [EnableRateLimiting("publica-leads")]
    public async Task<ActionResult<PublicLeadDto>> Lead([FromBody] CreateLeadPublicoDto dto)
    {
        if (dto.ImovelId.HasValue && !await publica.ImovelPublicadoAsync(dto.ImovelId.Value))
            throw new ValidationException("Imóvel não está publicado para contato.");

        var lead = await leads.CriarPublicoAsync(dto);
        // Sem Location (a rota é POST-only) e sem dados internos do imóvel/lead.
        return StatusCode(StatusCodes.Status201Created, new PublicLeadDto(lead.Id, lead.CriadoEm));
    }
}

