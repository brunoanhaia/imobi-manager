using System.Text.Json;
using ImobiManager.Api.Common;
using Microsoft.Extensions.Caching.Memory;

namespace ImobiManager.Api.Indices;

/// <summary>Índices de reajuste — fontes públicas.</summary>
public class IndiceOptions
{
    /// <summary>API pública de séries do IBGE (IPCA — série 433, variação mensal).</summary>
    public string IbgeUrl { get; set; } = "https://servicodados.ibge.org.br/api/beta/agregados/1737/series/433?last=12";
}

public record IndiceDto(decimal Percentual, string Referencia, string Fonte);

/// <summary>
/// B7 — Índices automáticos para reajuste anual.
/// IPCA: acumulado dos últimos 12 meses via API pública do IBGE (cache 6h).
/// IGP-M: a FGV não publica API aberta — o percentual é lançado manualmente.
/// </summary>
public class IndiceService(HttpClient http, IMemoryCache cache, IOptionsSnapshot<IndiceOptions> opts)
{
    private static readonly TimeSpan Cache = TimeSpan.FromHours(6);

    public async Task<IndiceDto> ObterIpcaAcumuladoAsync()
    {
        return (await cache.GetOrCreateAsync("indice:ipca12m", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = Cache;

            List<(DateOnly Referencia, decimal Variacao)> variacoes;
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                var json = await http.GetStringAsync(opts.Value.IbgeUrl, cts.Token);
                variacoes = ParsearIbge(json);
            }
            catch (Exception)
            {
                throw new AppException(503,
                    "Índice IPCA indisponível agora — informe o percentual manualmente e tente mais tarde.");
            }

            if (variacoes.Count < 12)
                throw new AppException(503,
                    "Índice IPCA com histórico insuficiente — informe o percentual manualmente.");

            var acumulado = Acumular(variacoes.Take(12).Select(v => v.Variacao));
            var ultima = variacoes[0].Referencia;

            return new IndiceDto(
                acumulado,
                $"IPCA acumulado 12 meses até {Formato.NomeMes(ultima.Month)}/{ultima.Year:0000}",
                "IBGE — API de séries (série 433, composição de 12 variações mensais)");
        }))!;
    }

    /// <summary>Composição dos 12 meses: Π(1 + v/100) − 1.</summary>
    internal static decimal Acumular(IEnumerable<decimal> variacoesMensais)
    {
        var fator = 1m;
        foreach (var v in variacoesMensais)
        {
            fator *= 1 + v / 100m;
        }
        var acumulado = (fator - 1) * 100m;
        return Math.Round(acumulado, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>Parse da resposta da API de séries do IBGE (JSON de amostra coberto por teste).</summary>
    internal static List<(DateOnly Referencia, decimal Variacao)> ParsearIbge(string json)
    {
        var retorno = new List<(DateOnly, decimal)>();

        using var doc = JsonDocument.Parse(json);
        foreach (var serie in doc.RootElement.EnumerateArray())
        {
            if (!serie.TryGetProperty("resultados", out var resultados)) continue;

            foreach (var resultado in resultados.EnumerateArray())
            {
                var periodos = new List<string>();
                if (resultado.TryGetProperty("periodos", out var p))
                {
                    foreach (var prop in p.EnumerateObject())
                        periodos.Add(prop.Name);
                }

                var valores = new List<string>();
                if (resultado.TryGetProperty("series", out var s))
                {
                    var primeira = s.EnumerateArray().FirstOrDefault();
                    if (primeira.ValueKind == JsonValueKind.Object &&
                        primeira.TryGetProperty("serie", out var serieValores))
                    {
                        foreach (var prop in serieValores.EnumerateObject())
                            valores.Add(prop.Value.GetString() ?? string.Empty);
                    }
                }

                // A mesma resposta pode repetir o período por localidade — deduplica.
                for (var i = 0; i < periodos.Count && i < valores.Count; i++)
                {
                    var chave = periodos[i];
                    if (!DateOnly.TryParseExact(chave, "yyyyMM", out var referencia)) continue;
                    if (!decimal.TryParse(valores[i], out var variacao)) continue;
                    if (retorno.Any(r => r.Item1 == referencia)) continue;
                    retorno.Add((referencia, variacao));
                }
            }
        }

        return retorno.OrderByDescending(r => r.Item1).ToList();
    }
}
