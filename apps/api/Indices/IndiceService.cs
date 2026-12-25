using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using ImobiManager.Api.Common;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ImobiManager.Api.Indices;

/// <summary>Índices de reajuste — fontes públicas.</summary>
public class IndiceOptions
{
    /// <summary>
    /// API v3 de agregados do IBGE: tabela 1737 (IPCA), variável 433 (variação mensal),
    /// últimos 12 períodos, Brasil.
    /// </summary>
    public const string DefaultIbgeUrl =
        "https://servicodados.ibge.gov.br/api/v3/agregados/1737/periodos/-12/variaveis/433?localidades=N1[1]";

    public string IbgeUrl { get; set; } = DefaultIbgeUrl;
}

public record IndiceDto(decimal Percentual, string Referencia, string Fonte);

/// <summary>
/// B7 — Índices automáticos para reajuste anual.
/// IPCA: acumulado composto dos últimos 12 meses via API pública do IBGE (cache 6h).
/// IGP-M: a FGV não publica API aberta — o percentual é lançado manualmente.
/// Falha de rede/formato → 503 com instruções (o reajuste manual já existe).
/// </summary>
public class IndiceService(
    HttpClient http,
    IMemoryCache cache,
    IOptionsSnapshot<IndiceOptions> opts,
    ILogger<IndiceService> logger)
{
    internal const string CacheKey = "indice:ipca12m";
    private const int MaxResponseBytes = 1_000_000;
    private static readonly string IbgeHost = new Uri(IndiceOptions.DefaultIbgeUrl).Host;
    private static readonly TimeSpan Cache = TimeSpan.FromHours(6);
    internal static readonly ConcurrentDictionary<string, Lazy<Task<IndiceDto>>> InFlight = new();

    public async Task<IndiceDto> ObterIpcaAcumuladoAsync()
    {
        if (cache.TryGetValue(CacheKey, out IndiceDto? cached) && cached is not null)
            return cached;

        var task = InFlight.GetOrAdd(CacheKey, _ =>
            new Lazy<Task<IndiceDto>>(RefreshAsync, LazyThreadSafetyMode.ExecutionAndPublication));
        try
        {
            return await task.Value;
        }
        finally
        {
            Untrack(task);
        }
    }

    /// <summary>Removes the entry only when it is still the given in-flight task.</summary>
    internal static bool Untrack(Lazy<Task<IndiceDto>> task) =>
        ((ICollection<KeyValuePair<string, Lazy<Task<IndiceDto>>>>)InFlight)
            .Remove(new(CacheKey, task));

    private async Task<IndiceDto> RefreshAsync()
    {
        var uri = ValidarUrl(opts.Value.IbgeUrl);
        List<(DateOnly Referencia, decimal Variacao)> variacoes;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var json = await ObterJsonLimitadoAsync(uri, cts.Token);
            variacoes = ParsearIbgeV3(json);
        }
        catch (AppException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Falha ao obter o IPCA no IBGE ({Uri}).", uri);
            throw new AppException(503,
                "Índice IPCA indisponível agora — informe o percentual manualmente e tente mais tarde.");
        }

        if (variacoes.Count < 12)
            throw new AppException(503,
                "Índice IPCA com histórico insuficiente — informe o percentual manualmente.");

        var acumulado = Acumular(variacoes.Take(12).Select(v => v.Variacao));
        var ultima = variacoes[0].Referencia;

        var dto = new IndiceDto(
            acumulado,
            $"IPCA acumulado 12 meses até {Formato.NomeMes(ultima.Month)}/{ultima.Year:0000}",
            "IBGE — API v3 de agregados (tabela 1737, série 433)");
        cache.Set(CacheKey, dto, new MemoryCacheEntryOptions
        {
            Size = 1,
            AbsoluteExpirationRelativeToNow = Cache,
        });
        return dto;
    }

    private Uri ValidarUrl(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !uri.Host.Equals(IbgeHost, StringComparison.OrdinalIgnoreCase))
        {
            logger.LogError("Configured IBGE URL rejected; expected HTTPS on host {Host}.", IbgeHost);
            throw new AppException(503,
                "Índice IPCA indisponível agora — informe o percentual manualmente e tente mais tarde.");
        }
        return uri;
    }

    private async Task<string> ObterJsonLimitadoAsync(Uri uri, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > MaxResponseBytes)
            throw new InvalidOperationException("IBGE response exceeds the size limit.");

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxResponseBytes)
                throw new InvalidOperationException("IBGE response exceeds the size limit.");
            buffer.Write(chunk, 0, read);
        }
        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    /// <summary>Composição dos 12 meses: Π(1 + v/100) − 1.</summary>
    internal static decimal Acumular(IEnumerable<decimal> variacoesMensais)
    {
        var fator = 1m;
        foreach (var v in variacoesMensais)
        {
            fator *= 1 + v / 100m;
        }
        return Math.Round((fator - 1) * 100m, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Parse da resposta da API v3 do IBGE:
    /// [{ "id": "433", "periodos": [ { "periodo": { "id": "202611" }, "resultados": [ { "serie": { "202611": "0.24" } } ] } ] }]
    /// Amostra coberta por teste unitário; ajustes de formato ficam isolados aqui.
    /// </summary>
    internal static List<(DateOnly Referencia, decimal Variacao)> ParsearIbgeV3(string json)
    {
        var retorno = new List<(DateOnly, decimal)>();

        using var doc = JsonDocument.Parse(json);
        foreach (var variavel in doc.RootElement.EnumerateArray())
        {
            if (!variavel.TryGetProperty("periodos", out var periodos)) continue;

            foreach (var item in periodos.EnumerateArray())
            {
                if (!item.TryGetProperty("periodo", out var periodo)) continue;
                if (!periodo.TryGetProperty("id", out var idProp)) continue;
                var chave = idProp.GetString();
                if (string.IsNullOrEmpty(chave) || chave.Length != 6) continue;
                if (!DateOnly.TryParseExact(chave, "yyyyMM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var referencia)) continue;

                if (!item.TryGetProperty("resultados", out var resultados)) continue;
                foreach (var resultado in resultados.EnumerateArray())
                {
                    if (!resultado.TryGetProperty("serie", out var serie)) continue;
                    if (!serie.TryGetProperty(chave, out var valorProp)) continue;

                    var texto = valorProp.GetString();
                    if (string.IsNullOrEmpty(texto) || texto == "..." || texto == "-") continue;
                    if (!decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out var variacao)) continue;

                    if (!retorno.Any(r => r.Item1 == referencia))
                        retorno.Add((referencia, variacao));
                }
            }
        }

        return retorno.OrderByDescending(r => r.Item1).ToList();
    }
}
