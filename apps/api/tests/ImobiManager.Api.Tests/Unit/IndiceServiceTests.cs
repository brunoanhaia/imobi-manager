using ImobiManager.Api.Indices;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

/// <summary>B7 — composição do IPCA e parse da API v3 do IBGE.</summary>
public class IndiceServiceTests
{
    [Fact]
    public void Acumular_ComposicaoDeDozeVariacoes()
    {
        // 12 meses de 0,50%: Π(1,005) ≈ 6,17%
        var acumulado = IndiceService.Acumular(Enumerable.Repeat(0.5m, 12));
        Assert.Equal(6.17m, acumulado);
    }

    [Fact]
    public void Acumular_VariacaoUnicaEhElaMesma()
    {
        Assert.Equal(0.24m, IndiceService.Acumular(new[] { 0.24m }));
    }

    [Fact]
    public void Acumular_Deflacao_ContaNegativo()
    {
        // 12 meses de -0,10%: Π(0,999) ≈ -1,19%
        var acumulado = IndiceService.Acumular(Enumerable.Repeat(-0.1m, 12));
        Assert.Equal(-1.19m, acumulado);
    }

    [Fact]
    public void ParsearIbgeV3_ExtraiDozePeriodosEmOrdemDescrescente()
    {
        // Amostra no formato da API v3 (tabela 1737, série 433) com 12 períodos.
        var periodos = Enumerable.Range(0, 12).Select(i =>
        {
            var mes = 12 - i; // 202612, 202611, ..., 202601
            var chave = $"2026{mes:00}";
            var valor = (0.2m + i * 0.01m).ToString("0.00");
            return $$"""
                { "periodo": { "id": "{{chave}}" }, "resultados": [ { "serie": { "{{chave}}": "{{valor}}" } } ] }
                """;
        });

        var amostra = $$"""
            [ { "id": "433", "periodos": [ {{string.Join(",\n    ", periodos)}} ] } ]
            """;

        var variacoes = IndiceService.ParsearIbgeV3(amostra);

        Assert.Equal(12, variacoes.Count);
        Assert.Equal(new DateOnly(2026, 12, 1), variacoes[0].Referencia);
        Assert.Equal(new DateOnly(2026, 1, 1), variacoes[^1].Referencia);
        Assert.Equal(0.20m, variacoes[0].Variacao);
        Assert.Equal(0.31m, variacoes[^1].Variacao);
    }

    [Fact]
    public void ParsearIbgeV3_IgnoraPeriodosInvalidosEFaltantes()
    {
        var amostra = """
            [ { "id": "433", "periodos": [
              { "periodo": { "id": "202611" }, "resultados": [ { "serie": { "202611": "0.24" } } ] },
              { "periodo": { "id": "202611" }, "resultados": [ { "serie": { "202611": "0.24" } } ] },
              { "periodo": { "id": "202610" }, "resultados": [ { "serie": { "202610": "..." } } ] },
              { "periodo": { "id": "lixo" }, "resultados": [ { "serie": { "lixo": "1" } } ] }
            ] } ]
            """;

        var variacoes = IndiceService.ParsearIbgeV3(amostra);

        Assert.Single(variacoes);
        Assert.Equal(new DateOnly(2026, 11, 1), variacoes[0].Referencia);
        Assert.Equal(0.24m, variacoes[0].Variacao);
    }
}
