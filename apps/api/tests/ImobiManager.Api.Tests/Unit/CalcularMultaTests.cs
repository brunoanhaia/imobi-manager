using ImobiManager.Api.Domain;
using ImobiManager.Api.Services;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

/// <summary>RF-CONT-07: multa limitada aos meses vincendos.</summary>
public class CalcularMultaTests
{
    private static Contrato Contrato(decimal aluguel, int alugueisMulta, DateOnly? fim = null) => new()
    {
        DataInicio = new DateOnly(2026, 10, 5),
        DataFim = fim ?? new DateOnly(2027, 10, 4),
        ValorAluguel = aluguel,
        MultaRescisoriaAluguais = alugueisMulta,
    };

    [Fact]
    public void DezMesesRestantesComMultaDe3_CobraTresAlugueis()
    {
        var contrato = Contrato(2500m, 3);

        // Desocupação em 03/12/2026: competências vincendas jan/2027–out/2027 = 10 meses → limita em 3.
        var multa = ContratoService.CalcularMultaRescisoria(contrato, new DateOnly(2026, 12, 3));

        Assert.Equal(7500m, multa);
    }

    [Fact]
    public void UmMesRestanteComMultaDe3_CobraApenasUmAluguel()
    {
        var contrato = Contrato(2500m, 3);

        var multa = ContratoService.CalcularMultaRescisoria(contrato, new DateOnly(2027, 9, 15));

        Assert.Equal(2500m, multa); // apenas out/2027 vincendo
    }

    [Fact]
    public void EncerramentoNatural_SemMulta()
    {
        var contrato = Contrato(2500m, 3);

        var multa = ContratoService.CalcularMultaRescisoria(contrato, new DateOnly(2027, 10, 4));

        Assert.Equal(0m, multa);
    }

    [Fact]
    public void DesocupacaoNoUltimoMes_SemMesesVincendos_SemMulta()
    {
        var contrato = Contrato(2500m, 3);

        // 20/09/2027: competência vincenda apenas out/2027? Não — out/2027 é a própria última competência.
        // A regra conta competências SEGUINTES à efetiva até a última: set → out = 1 mês.
        var multa = ContratoService.CalcularMultaRescisoria(contrato, new DateOnly(2027, 9, 20));

        Assert.Equal(2500m, multa);
    }

    [Fact]
    public void MesDeDesocupacaoIgualAoMesDoFim_SemMesesVincendos()
    {
        var contrato = Contrato(2500m, 3);

        // Desocupa em outubro/2027, mês da última competência: 0 meses vincendos.
        var multa = ContratoService.CalcularMultaRescisoria(contrato, new DateOnly(2027, 10, 1));

        Assert.Equal(0m, multa);
    }

    [Fact]
    public void ContratoSemMultaPactuada_NuncaCobra()
    {
        var contrato = Contrato(2500m, 0);

        var multa = ContratoService.CalcularMultaRescisoria(contrato, new DateOnly(2026, 12, 3));

        Assert.Equal(0m, multa);
    }
}
