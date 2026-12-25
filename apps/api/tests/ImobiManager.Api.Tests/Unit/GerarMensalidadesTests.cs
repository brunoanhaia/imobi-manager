using ImobiManager.Api.Domain;
using ImobiManager.Api.Services;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

/// <summary>
/// RF-CONT-06: prorata die — a soma das mensalidades é exatamente o prazo × aluguel.
/// </summary>
public class GerarMensalidadesTests
{
    private static Contrato Contrato(DateOnly inicio, DateOnly fim, decimal aluguel = 4200m, int diaVencimento = 10) => new()
    {
        DataInicio = inicio,
        DataFim = fim,
        ValorAluguel = aluguel,
        ValorCondominio = 0,
        ValorIptu = 0,
        DiaVencimento = diaVencimento,
    };

    [Fact]
    public void VigenciaDeMesesCheios_GeraParcelasCheias()
    {
        var contrato = Contrato(new DateOnly(2026, 12, 1), new DateOnly(2027, 11, 30));

        var mensalidades = ContratoService.GerarMensalidades(contrato);

        Assert.Equal(12, mensalidades.Count);
        Assert.All(mensalidades, m => Assert.Equal(4200m, m.ValorAluguel));
        Assert.Equal(new DateOnly(2026, 12, 10), mensalidades[0].Vencimento);
        Assert.Equal(new DateOnly(2027, 11, 10), mensalidades[^1].Vencimento);
    }

    [Fact]
    public void InicioAposDiaVencimento_PrimeiraProporcionalComVencimentoDeslocado()
    {
        // Start 15/12, due day 10 → 17 usage days (15–31/12), first charge due on usage start (15/12),
        // avoiding collision with the second installment (10/01).
        var contrato = Contrato(new DateOnly(2026, 12, 15), new DateOnly(2027, 12, 14));

        var mensalidades = ContratoService.GerarMensalidades(contrato);

        Assert.Equal(13, mensalidades.Count);
        var primeira = mensalidades[0];
        Assert.Equal(new DateOnly(2026, 12, 1), primeira.Competencia);
        Assert.Equal(new DateOnly(2026, 12, 15), primeira.Vencimento);
        Assert.Equal(new DateOnly(2027, 1, 10), mensalidades[1].Vencimento);
        Assert.Equal(2303.23m, primeira.ValorAluguel); // 4200 × 17/31
    }

    [Fact]
    public void FimNoMeioDoMes_UltimaProporcional()
    {
        var contrato = Contrato(new DateOnly(2026, 12, 15), new DateOnly(2027, 12, 14));

        var mensalidades = ContratoService.GerarMensalidades(contrato);

        var ultima = mensalidades[^1];
        Assert.Equal(new DateOnly(2027, 12, 1), ultima.Competencia);
        Assert.Equal(new DateOnly(2027, 12, 10), ultima.Vencimento); // dia 10 ≤ dia 14 do fim
        Assert.Equal(1896.77m, ultima.ValorAluguel); // 4200 × 14/31
    }

    [Fact]
    public void SomaDasParcelas_IgualPrazoVezesAluguel()
    {
        // 12 meses exatos iniciando no meio do mês: 0,548 + 11 + 0,452 = 12.
        var contrato = Contrato(new DateOnly(2026, 12, 15), new DateOnly(2027, 12, 14));

        var soma = ContratoService.GerarMensalidades(contrato).Sum(m => m.ValorAluguel);

        Assert.Equal(12 * 4200m, soma);
    }

    [Fact]
    public void InicioAntesDoDiaVencimento_PrimeiraProporcionalNoMesmoVencimento()
    {
        // Início 05/10, vencimento dia 10 → 27 dias de uso, vence em 10/10 (sem deslocar).
        var contrato = Contrato(new DateOnly(2026, 10, 5), new DateOnly(2027, 10, 4), aluguel: 2500m);

        var mensalidades = ContratoService.GerarMensalidades(contrato);

        var primeira = mensalidades[0];
        Assert.Equal(new DateOnly(2026, 10, 10), primeira.Vencimento);
        Assert.Equal(2177.42m, primeira.ValorAluguel); // 2500 × 27/31
    }

    [Fact]
    public void FimAntesDoDiaVencimento_UltimaVenceNaDataFim()
    {
        // Contrato acaba dia 04/10 e o vencimento é dia 10 → última vence na própria data fim.
        var contrato = Contrato(new DateOnly(2026, 10, 5), new DateOnly(2027, 10, 4), aluguel: 2500m);

        var mensalidades = ContratoService.GerarMensalidades(contrato);

        Assert.Equal(new DateOnly(2027, 10, 4), mensalidades[^1].Vencimento);
        Assert.Equal(322.58m, mensalidades[^1].ValorAluguel); // 2500 × 4/31
    }

    [Fact]
    public void ContratoDentroDeUmUnicoMes_ProporcionalInicioFim()
    {
        // 05/01 a 20/01: 16 dias de um mês de 31.
        var contrato = Contrato(new DateOnly(2027, 1, 5), new DateOnly(2027, 1, 20));

        var mensalidades = ContratoService.GerarMensalidades(contrato);

        Assert.Single(mensalidades);
        Assert.Equal(16, contrato.DataFim.DayNumber - contrato.DataInicio.DayNumber + 1);
        Assert.Equal(Math.Round(4200m * 16 / 31, 2, MidpointRounding.AwayFromZero), mensalidades[0].ValorAluguel);
    }

    [Fact]
    public void EncargosFixosReplicadosEmTodasAsParcelas()
    {
        var contrato = Contrato(new DateOnly(2026, 12, 1), new DateOnly(2027, 11, 30));
        contrato.ValorCondominio = 450m;
        contrato.ValorIptu = 120m;

        var mensalidades = ContratoService.GerarMensalidades(contrato);

        Assert.All(mensalidades, m => Assert.Equal(570m, m.ValorCondominio + m.ValorIptu));
        Assert.Equal(1, mensalidades[0].Sequencia);
        Assert.Equal(12, mensalidades[^1].Sequencia);
    }

    [Fact]
    public void FixedChargesAreProratedInPartialMonths()
    {
        var contrato = Contrato(new DateOnly(2026, 12, 15), new DateOnly(2027, 12, 14));
        contrato.ValorCondominio = 450m;
        contrato.ValorIptu = 120m;

        var mensalidades = ContratoService.GerarMensalidades(contrato);

        Assert.Equal(13, mensalidades.Count);
        Assert.Equal(246.77m, mensalidades[0].ValorCondominio); // 450 × 17/31
        Assert.Equal(65.81m, mensalidades[0].ValorIptu);        // 120 × 17/31
        Assert.Equal(450m, mensalidades[1].ValorCondominio);
        Assert.Equal(120m, mensalidades[1].ValorIptu);
    }

    [Fact]
    public void StartAfterDueDay_FirstDueDateIsStartDate_NotSameAsSecond()
    {
        var contrato = Contrato(new DateOnly(2026, 12, 15), new DateOnly(2027, 12, 14), diaVencimento: 10);

        var mensalidades = ContratoService.GerarMensalidades(contrato);

        Assert.Equal(new DateOnly(2026, 12, 15), mensalidades[0].Vencimento);
        Assert.Equal(new DateOnly(2027, 1, 10), mensalidades[1].Vencimento);
        Assert.NotEqual(mensalidades[0].Vencimento, mensalidades[1].Vencimento);
    }
}
