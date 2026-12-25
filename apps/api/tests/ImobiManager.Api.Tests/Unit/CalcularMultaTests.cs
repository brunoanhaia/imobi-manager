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

        // Termination on 03/12/2026: 305 of 364 remaining days (Lei 8.245/91, art. 4º).
        var multa = ContratoService.CalcularMultaRescisoria(contrato, new DateOnly(2026, 12, 3));

        Assert.Equal(6284.34m, multa);
    }

    [Fact]
    public void UmMesRestanteComMultaDe3_CobraProporcionalAosDiasRestantes()
    {
        var contrato = Contrato(2500m, 3);

        var multa = ContratoService.CalcularMultaRescisoria(contrato, new DateOnly(2027, 9, 15));

        Assert.Equal(391.48m, multa); // 19/364 remaining days × 7500
    }

    [Fact]
    public void EncerramentoNatural_SemMulta()
    {
        var contrato = Contrato(2500m, 3);

        var multa = ContratoService.CalcularMultaRescisoria(contrato, new DateOnly(2027, 10, 4));

        Assert.Equal(0m, multa);
    }

    [Fact]
    public void DesocupacaoNoUltimoMes_CobraProporcionalAosDiasRestantes()
    {
        var contrato = Contrato(2500m, 3);

        var multa = ContratoService.CalcularMultaRescisoria(contrato, new DateOnly(2027, 9, 20));

        Assert.Equal(288.46m, multa); // 14/364 × 7500
    }

    [Fact]
    public void MesDeDesocupacaoIgualAoMesDoFim_CobraProporcionalAosDiasRestantes()
    {
        var contrato = Contrato(2500m, 3);

        var multa = ContratoService.CalcularMultaRescisoria(contrato, new DateOnly(2027, 10, 1));

        Assert.Equal(61.81m, multa); // 3/364 × 7500
    }

    [Fact]
    public void ContratoSemMultaPactuada_NuncaCobra()
    {
        var contrato = Contrato(2500m, 0);

        var multa = ContratoService.CalcularMultaRescisoria(contrato, new DateOnly(2026, 12, 3));

        Assert.Equal(0m, multa);
    }
}
