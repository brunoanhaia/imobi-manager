using ImobiManager.Api.Domain;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

/// <summary>
/// B6 — Encargos moratórios: multa de 10% e juros de 1% ao mês pro rata die,
/// conforme pactuado na cláusula DO VALOR E DO PAGAMENTO do contrato.
/// </summary>
public class MoraTests
{
    private static readonly DateOnly Vencimento = new(2026, 10, 10);

    [Fact]
    public void NaoVencida_NaoContaAtraso()
    {
        Assert.Equal(0, Mora.DiasAtraso(Vencimento, Vencimento));
        Assert.Equal(0, Mora.DiasAtraso(Vencimento, Vencimento.AddDays(-5)));
        Assert.Equal(0m, Mora.Juros(3070m, 0));
    }

    [Fact]
    public void MultaEFixaDeDezPorCento()
    {
        // 10% sobre R$ 3.070,00 = R$ 307,00
        Assert.Equal(307m, Mora.Multa(3070m));
    }

    [Fact]
    public void Juros_UmPorCentoAoMesProRataDie()
    {
        // 30 dias de atraso sobre 3.070: 1% = 30,70 (um mês cheio)
        Assert.Equal(30.70m, Mora.Juros(3070m, 30));

        // 15 dias: metade do mês → 15,35
        Assert.Equal(15.35m, Mora.Juros(3070m, 15));

        // 45 dias: um mês e meio → 46,05
        Assert.Equal(46.05m, Mora.Juros(3070m, 45));
    }

    [Fact]
    public void Calcular_RetornaComponentesConsistentes()
    {
        var hoje = new DateOnly(2026, 12, 3); // 54 dias após 10/10
        var (dias, multa, juros) = Mora.Calcular(Vencimento, 3070m, hoje);

        Assert.Equal(54, dias);
        Assert.Equal(307m, multa);
        // 3070 × 0,01 × 54/30 = 55,26
        Assert.Equal(55.26m, juros);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void JurosComDiasNegativosOuZero_EhZero(int dias)
    {
        Assert.Equal(0m, Mora.Juros(3070m, dias));
    }

    [Fact]
    public void Calcular_SemAtraso_ZeraDiasMultaEJuros()
    {
        Assert.Equal((0, 0m, 0m), Mora.Calcular(Vencimento, 3070m, Vencimento));
        Assert.Equal((0, 0m, 0m), Mora.Calcular(Vencimento, 3070m, Vencimento.AddDays(-1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void Calcular_ValorDevidoNaoPositivo_ZeraEncargos(decimal valor)
    {
        var hoje = Vencimento.AddDays(15);
        Assert.Equal((0, 0m, 0m), Mora.Calcular(Vencimento, valor, hoje));
        Assert.Equal(15, Mora.DiasAtraso(Vencimento, hoje));
    }
}
