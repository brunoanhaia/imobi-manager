using ImobiManager.Api.Common;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

public class DocsValidationTests
{
    [Theory]
    [InlineData("11144477735")]      // CPF clássico de teste válido
    [InlineData("22255588846")]
    public void CpfValido_EhAceito(string cpf)
    {
        Assert.True(DocsValidation.CpfValido(cpf));
    }

    [Fact]
    public void SomenteDigitos_NormalizaPontuacao()
    {
        Assert.Equal("33366699957", DocsValidation.SomenteDigitos("333.666.999-57"));
    }

    [Theory]
    [InlineData("11111111111")]      // dígitos repetidos
    [InlineData("11144477734")]      // DV1 errado
    [InlineData("1114447773")]       // tamanho errado
    public void CpfInvalido_EhRejeitado(string cpf)
    {
        Assert.False(DocsValidation.CpfValido(cpf));
    }

    [Theory]
    [InlineData("11222333000181")]   // exemplo clássico válido
    [InlineData("12345678000195")]   // DV1=9, DV2=5
    public void CnpjValido_EhAceito(string cnpj)
    {
        Assert.True(DocsValidation.CnpjValido(cnpj));
    }

    [Theory]
    [InlineData("00000000000000")]
    [InlineData("12345678000190")]  // DV2 correto seria 5 — dígito popular, mas inválido
    [InlineData("11222333000182")]  // DV2 errado
    [InlineData("1234567800019")]   // tamanho errado
    public void CnpjInvalido_EhRejeitado(string cnpj)
    {
        Assert.False(DocsValidation.CnpjValido(cnpj));
    }
}

public class FormatoTests
{
    [Fact]
    public void Brl_UsaPadraoBrasileiro()
    {
        Assert.Equal("R$ 1.500,00", Formato.Brl(1500m));
        Assert.Equal("R$ 0,10", Formato.Brl(0.10m));
        Assert.Equal("R$ 12.345.678,90", Formato.Brl(12345678.90m));
    }

    [Fact]
    public void DataExtenso_FormatoDeContrato()
    {
        Assert.Equal("3 de dezembro de 2026", Formato.DataExtenso(new DateOnly(2026, 12, 3)));
    }

    [Fact]
    public void Percentual_UsaPadraoBrasileiro()
    {
        Assert.Equal("10,00%", Formato.Percentual(10m));
        Assert.Equal("5,50%", Formato.Percentual(5.5m));
        Assert.Equal("0,50%", Formato.Percentual(0.50m));
    }

    [Theory]
    [InlineData(1, "1 (um) mês")]
    [InlineData(6, "6 (seis) meses")]
    [InlineData(12, "12 (doze) meses")]
    [InlineData(13, "13 (treze) meses")]
    [InlineData(24, "24 (vinte e quatro) meses")]
    [InlineData(30, "30 (trinta) meses")]
    [InlineData(36, "36 (trinta e seis) meses")]
    [InlineData(60, "60 (sessenta) meses")]
    public void PrazoExtenso_EscreveTodosOsPrazosPorExtenso(int meses, string esperado)
    {
        Assert.Equal(esperado, Formato.PrazoExtenso(meses));
    }

    [Fact]
    public void NumeroExtenso_AteDoze()
    {
        Assert.Equal("um", Formato.NumeroExtenso(1));
        Assert.Equal("três", Formato.NumeroExtenso(3));
        Assert.Equal("doze", Formato.NumeroExtenso(12));
    }

    [Fact]
    public void NumeroExtenso_AlemDeDoze()
    {
        Assert.Equal("treze", Formato.NumeroExtenso(13));
        Assert.Equal("vinte e quatro", Formato.NumeroExtenso(24));
        Assert.Equal("trinta e seis", Formato.NumeroExtenso(36));
        Assert.Equal("sessenta", Formato.NumeroExtenso(60));
        Assert.Equal("cem", Formato.NumeroExtenso(100));
        Assert.Equal("cento e um", Formato.NumeroExtenso(101));
    }
}
