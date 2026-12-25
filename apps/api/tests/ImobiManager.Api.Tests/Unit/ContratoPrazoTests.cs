using ImobiManager.Api.Domain;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

public class ContratoPrazoTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(24)]
    [InlineData(30)]
    [InlineData(36)]
    [InlineData(60)]
    [InlineData(240)]
    public void PrazoMeses_FimNoAniversario_FechaOMesmoNumeroDeMeses(int meses)
    {
        var inicio = new DateOnly(2026, 1, 15);
        var fim = inicio.AddMonths(meses); // same day of month

        Assert.Equal(meses, Contrato.CalcularPrazoMeses(inicio, fim));
    }

    [Fact]
    public void PrazoMeses_DiaSeguinteAoAniversario_ContaOMesSeguinte()
    {
        var inicio = new DateOnly(2026, 1, 15);
        Assert.Equal(12, Contrato.CalcularPrazoMeses(inicio, new DateOnly(2027, 1, 15)));
        Assert.Equal(13, Contrato.CalcularPrazoMeses(inicio, new DateOnly(2027, 1, 16)));
    }

    [Fact]
    public void PrazoMeses_FimDeJaneiroParaFevereiro_ContaUmMes()
    {
        Assert.Equal(1, Contrato.CalcularPrazoMeses(new DateOnly(2026, 1, 31), new DateOnly(2026, 2, 28)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(24)]
    [InlineData(30)]
    [InlineData(36)]
    [InlineData(60)]
    public void PrazoMeses_ContratoIniciadoNoMeioDoMes_ContaMesesCorretos(int meses)
    {
        var inicio = new DateOnly(2026, 1, 15);
        var fim = inicio.AddMonths(meses).AddDays(-1); // dia 14 do mês final
        var contrato = new Contrato { DataInicio = inicio, DataFim = fim };

        Assert.Equal(meses, contrato.PrazoMeses);
        Assert.Equal(meses, Contrato.CalcularPrazoMeses(inicio, fim));
    }
}
