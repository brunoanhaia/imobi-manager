using System.Text.Json;
using ImobiManager.Api.Common;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace ImobiManager.Api.Indices;

/// <summary>Índices de reajuste — fontes públicas.</summary>
public class IndiceOptions
{
    /// <summary>
    /// API v3 de agregados do IBGE: tabela 1737 (IPCA), variável 433 (variação mensal),
    /// últimos 12 períodos, Brasil.
    /// </summary>
    public string IbgeUrl { get; set; } =
        "https://servicodados.ibge.org.br/api/v3/agregados/1737/periodos/-12/variaveis/433?localidades=N1[1]";
}

public record IndiceDto(decimal Percentual, string Referencia, string Fonte);

/// <summary>
/// B7 — Índices automáticos para reajuste anual.
/// IPCA: acumulado composto dos últimos 12 meses via API pública do IBGE (cache 6h).
/// IGP-M: a FGV não publica API aberta — o percentual é lançado manualmente.
/// Falha de rede/formato → 503 com instruções (o reajuste manual já existe).
/// </summary>
public class IndiceService(HttpClient http, IMemoryCache cache, IOptionsSnapshot<IndiceOptions> opts)
{
    private static readonly TimeSpan Cache = TimeSpan.FromHours(6);

    public async Task<IndiceDto> ObterIpcaAcumuladoAsync()
    {
        return (await cache.GetOrCreateAsync("indice:ipca12m", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = Cache;
            entry.Size = 1; // required because the cache has a SizeLimit

            List<(DateOnly Referencia, decimal Variacao)> variacoes;
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                var json = await http.GetStringAsync(opts.Value.IbgeUrl, cts.Token);
                variacoes = ParsearIbgeV3(json);
            }
            catch (AppException)
            {
                throw;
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
                "IBGE — API v3 de agregados (tabela 1737, série 433)");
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
                if (!DateOnly.TryParseExact(chave, "yyyyMM", out var referencia)) continue;

                if (!item.TryGetProperty("resultados", out var resultados)) continue;
                foreach (var resultado in resultados.EnumerateArray())
                {
                    if (!resultado.TryGetProperty("serie", out var serie)) continue;
                    if (!serie.TryGetProperty(chave, out var valorProp)) continue;

                    var texto = valorProp.GetString();
                    if (string.IsNullOrEmpty(texto) || texto == "..." || texto == "-") continue;
                    if (!decimal.TryParse(texto, out var variacao)) continue;

                    if (!retorno.Any(r => r.Item1 == referencia))
                        retorno.Add((referencia, variacao));
                }
            }
        }

        return retorno.OrderByDescending(r => r.Item1).ToList();
    }
}
