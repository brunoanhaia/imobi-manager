using ImobiManager.Api.Boletos;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

/// <summary>B2 — gateway simulado determinístico (emissões não pagáveis, mas auditáveis).</summary>
public class GatewaySimuladoTests
{
    private static readonly CobrancaDados Dados = new(7, 3070m, new DateOnly(2026, 12, 10), "Maria Souza");

    [Fact]
    public void Boleto_GeraLinhaDigitavelDe47DigitosComPontuacao()
    {
        var linha = GatewaySimulado.LinhaDigitavel(Dados);

        var digitos = linha.Replace(".", "").Replace(" ", "");
        Assert.Equal(47, digitos.Length);
        Assert.True(digitos.All(char.IsDigit), "linha digitável deve ser apenas dígitos após limpar pontuação");
        Assert.Contains(".", linha); // formato visual de boleto
    }

    [Fact]
    public void Boleto_EDeterministicoPorCobranca()
    {
        var linha1 = GatewaySimulado.LinhaDigitavel(Dados);
        var linha2 = GatewaySimulado.LinhaDigitavel(Dados);
        var outra = GatewaySimulado.LinhaDigitavel(Dados with { CobrancaId = 8 });

        Assert.Equal(linha1, linha2);     // mesma cobrança → mesmo código
        Assert.NotEqual(linha1, outra);   // cobrança diferente → código diferente
    }

    [Fact]
    public void Pix_ComecaComPrefixoEmvEMarcaSimulada()
    {
        var pix = GatewaySimulado.PixCopiaECola(Dados);

        Assert.StartsWith("000201", pix);            // prefixo EMV padrão de PIX
        Assert.Contains("SIMULADA-NAO-PAGAVEL", pix); // marca clara de simulação
        Assert.Contains("003070.00", pix);            // numeric padding for the amount
        Assert.True(pix.Length > 80);
    }

    [Fact]
    public void BoletoAndPix_DoNotOverflowForLargeAmounts()
    {
        var dados = Dados with { Valor = 50_000_000m };

        var linha = GatewaySimulado.LinhaDigitavel(dados);
        var pix = GatewaySimulado.PixCopiaECola(dados);

        Assert.Equal(47, linha.Replace(".", "").Replace(" ", "").Length);
        Assert.Contains("50000000.00", pix);
    }

    [Fact]
    public void DifferentInstallmentsWithSameAmount_ProduceDifferentCodes()
    {
        var a = Dados with { CobrancaId = 10, Valor = 1000m };
        var b = Dados with { CobrancaId = 11, Valor = 1000m };

        Assert.NotEqual(GatewaySimulado.LinhaDigitavel(a), GatewaySimulado.LinhaDigitavel(b));
        Assert.NotEqual(GatewaySimulado.PixCopiaECola(a), GatewaySimulado.PixCopiaECola(b));
    }

    [Fact]
    public async Task ViaBoletoRetornaLinhaEViaPixRetornaCodigo()
    {
        var gateway = new GatewaySimulado();

        var boleto = await gateway.EmitirAsync(Dados, Domain.CobrancaVia.Boleto);
        Assert.NotNull(boleto.LinhaDigitavel);
        Assert.Null(boleto.PixCopiaECola);

        var pix = await gateway.EmitirAsync(Dados, Domain.CobrancaVia.Pix);
        Assert.Null(pix.LinhaDigitavel);
        Assert.NotNull(pix.PixCopiaECola);
    }
}
