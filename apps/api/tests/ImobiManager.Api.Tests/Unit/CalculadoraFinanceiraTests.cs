using System.Globalization;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Services;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

/// <summary>
/// Issue #13 — fonte única dos cálculos financeiros: arredondamento AwayFromZero
/// por parcela, rendimento tributável separado de encargos de terceiros e ValorPago
/// da baixa respeitado.
/// </summary>
public class CalculadoraFinanceiraTests
{
    // InlineData não aceita decimal (atributos só suportam tipos primitivos).
    [Theory]
    [InlineData("100.05", "10", "10.01")] // 10,005 → AwayFromZero (ToEven daria 10,00)
    [InlineData("2500.00", "10", "250.00")]
    [InlineData("2303.23", "8", "184.26")] // 184,2584 → 184,26
    public void TaxaAdministracao_ArredondaAwayFromZeroPorParcela(string aluguel, string taxa, string esperado)
    {
        Assert.Equal(
            decimal.Parse(esperado, CultureInfo.InvariantCulture),
            CalculadoraFinanceira.TaxaAdministracao(
                decimal.Parse(aluguel, CultureInfo.InvariantCulture),
                decimal.Parse(taxa, CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void SemValorPago_UsaValorNominal()
    {
        // RF-FIN-04: repasse líquido = aluguel × (1 − taxa adm).
        var c = CalculadoraFinanceira.Calcular(2500m, 450m, 120m, null, 10m);

        Assert.Equal(2250m, c.RendimentoTributavel);
        Assert.Equal(2250m, c.RepasseLiquido);
        Assert.Equal(570m, c.EncargosTerceiros);
        Assert.Equal(2820m, c.TotalRepassado);
    }

    [Fact]
    public void ValorPagoIgualAoTotal_MantemComponentesNominais()
    {
        var c = CalculadoraFinanceira.Calcular(2500m, 450m, 120m, 3070m, 10m);

        Assert.Equal(2500m, c.Aluguel);
        Assert.Equal(450m, c.Condominio);
        Assert.Equal(120m, c.Iptu);
        Assert.Equal(250m, c.TaxaAdministracao);
        Assert.Equal(0m, c.Acrescimos);
        Assert.Equal(3070m, c.TotalRecebido);
    }

    [Fact]
    public void ValorPagoMaiorQueODevido_ExcedenteViraAcrescimoEMoraNaoInflaIrpf()
    {
        // Mora/juros recebidos não podem inflar aluguel nem rendimento tributável.
        var c = CalculadoraFinanceira.Calcular(2500m, 450m, 120m, 3200m, 10m);

        Assert.Equal(2500m, c.Aluguel);
        Assert.Equal(130m, c.Acrescimos);
        Assert.Equal(2250m, c.RendimentoTributavel);
        Assert.Equal(2380m, c.RepasseLiquido);
        Assert.Equal(570m, c.EncargosTerceiros);
        Assert.Equal(3200m, c.TotalRecebido);
        Assert.Equal(2950m, c.TotalRepassado); // recebido − taxa
    }

    [Fact]
    public void ValorPagoComDesconto_AbateAluguelEPreservaEncargosDeTerceiros()
    {
        var c = CalculadoraFinanceira.Calcular(2500m, 450m, 120m, 2970m, 10m); // desconto de 100

        Assert.Equal(2400m, c.Aluguel);
        Assert.Equal(450m, c.Condominio);
        Assert.Equal(120m, c.Iptu);
        Assert.Equal(240m, c.TaxaAdministracao);
        Assert.Equal(2160m, c.RendimentoTributavel);
        Assert.Equal(2160m, c.RepasseLiquido);
        Assert.Equal(2970m, c.TotalRecebido);
    }

    [Fact]
    public void ValorPagoMenorQueOsEncargos_RateiaEncargosEZeraAluguel()
    {
        var c = CalculadoraFinanceira.Calcular(2500m, 450m, 120m, 285m, 10m); // 50% dos encargos

        Assert.Equal(0m, c.Aluguel);
        Assert.Equal(225m, c.Condominio);
        Assert.Equal(60m, c.Iptu);
        Assert.Equal(0m, c.TaxaAdministracao);
        Assert.Equal(285m, c.TotalRecebido);
    }

    [Fact]
    public void TaxaComTerceiraCasaDecimal_ArredondaParaCima()
    {
        // 999,99 × 10% = 99,999 → 100,00 com AwayFromZero por parcela.
        var c = CalculadoraFinanceira.Calcular(999.99m, 0m, 0m, 999.99m, 10m);

        Assert.Equal(999.99m, c.Aluguel);
        Assert.Equal(100.00m, c.TaxaAdministracao);
        Assert.Equal(899.99m, c.RendimentoTributavel);
        Assert.Equal(999.99m, c.TotalRecebido);
    }

    [Fact]
    public void TaxaPorParcela_DifereDaTaxaCalculadaSobreOSimuladoAnual()
    {
        // 12 × 100,05 a 10%: por parcela 12 × 10,01 = 120,12; sobre o somatório anual 120,06.
        var porParcela = Enumerable.Range(0, 12)
            .Sum(_ => CalculadoraFinanceira.Calcular(100.05m, 0m, 0m, 100.05m, 10m).TaxaAdministracao);

        Assert.Equal(120.12m, porParcela);
        Assert.NotEqual(CalculadoraFinanceira.TaxaAdministracao(12 * 100.05m, 10m), porParcela);
    }

    [Fact]
    public void InformeEPrestacao_SeparamRendimentoTributavelDeEncargosDeTerceiros()
    {
        // Informe anual: condomínio e IPTU não podem entrar no rendimento tributável (IRPF).
        var informe = new InformeModel(
            "Locador", null, 2026,
            AluguelRecebido: 120000m, Condominios: 36000m, IPTU: 1200m,
            TaxaAdministracao: 12000m, AcrescimosRecebidos: 50m,
            Imoveis: Array.Empty<InformeImovel>());

        Assert.Equal(108000m, informe.RendimentoTributavel);  // 120000 − 12000
        Assert.Equal(108050m, informe.RepasseLiquido);         // 108000 + 50 de mora
        Assert.Equal(37200m, informe.EncargosTerceiros);       // 36000 + 1200
        Assert.Equal(145250m, informe.TotalRepassado);         // 108000 + 50 + 37200

        // Prestação mensal segue a mesma definição.
        var prestacao = new PrestacaoModel(
            "Locador", "janeiro de 2026",
            AluguelRecebido: 10000m, CondominioRecebido: 3000m, IPTURecebido: 100m,
            TaxaAdministracao: 1000m, AcrescimosRecebidos: 0m,
            TotalAtrasado: 0m, TotalEncargosMora: 0m,
            Imoveis: Array.Empty<PrestacaoImovel>());

        Assert.Equal(9000m, prestacao.RendimentoTributavel);
        Assert.Equal(9000m, prestacao.RepasseLiquido);
        Assert.Equal(3100m, prestacao.EncargosTerceiros);
        Assert.Equal(12100m, prestacao.TotalRepassado);
    }
}
