using System.Globalization;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Services;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

/// <summary>
/// Issue #13 — single source of truth for financial calculations: AwayFromZero rounding
/// per installment, taxable income separated from third-party charges and ValorPago
/// from settlement honored.
/// </summary>
public class FinancialCalculatorTests
{
    // InlineData does not accept decimal (attributes only support primitive types).
    [Theory]
    [InlineData("100.05", "10", "10.01")] // 10.005 → AwayFromZero (ToEven would give 10.00)
    [InlineData("2500.00", "10", "250.00")]
    [InlineData("2303.23", "8", "184.26")] // 184.2584 → 184.26
    public void AdministrationFee_RoundsAwayFromZeroPerParcel(string rent, string feePercent, string expected)
    {
        Assert.Equal(
            decimal.Parse(expected, CultureInfo.InvariantCulture),
            FinancialCalculator.AdministrationFee(
                decimal.Parse(rent, CultureInfo.InvariantCulture),
                decimal.Parse(feePercent, CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void WithoutAmountPaid_UsesNominalAmount()
    {
        // RF-FIN-04: net payout = rent × (1 − admin fee).
        var composition = FinancialCalculator.Calculate(2500m, 450m, 120m, null, 10m);

        Assert.Equal(2250m, composition.TaxableIncome);
        Assert.Equal(2250m, composition.NetPayout);
        Assert.Equal(570m, composition.ThirdPartyCharges);
        Assert.Equal(2820m, composition.TotalTransferred);
    }

    [Fact]
    public void AmountPaidEqualsTotal_KeepsNominalComponents()
    {
        var composition = FinancialCalculator.Calculate(2500m, 450m, 120m, 3070m, 10m);

        Assert.Equal(2500m, composition.Rent);
        Assert.Equal(450m, composition.CondominiumFee);
        Assert.Equal(120m, composition.PropertyTax);
        Assert.Equal(250m, composition.AdministrationFee);
        Assert.Equal(0m, composition.Additions);
        Assert.Equal(3070m, composition.TotalReceived);
    }

    [Fact]
    public void AmountPaidAboveDue_ExcessBecomesAdditionAndLatePaymentDoesNotInflateTaxableIncome()
    {
        // Late payment/interest received cannot inflate rent or taxable income.
        var composition = FinancialCalculator.Calculate(2500m, 450m, 120m, 3200m, 10m);

        Assert.Equal(2500m, composition.Rent);
        Assert.Equal(130m, composition.Additions);
        Assert.Equal(2250m, composition.TaxableIncome);
        Assert.Equal(2380m, composition.NetPayout);
        Assert.Equal(570m, composition.ThirdPartyCharges);
        Assert.Equal(3200m, composition.TotalReceived);
        Assert.Equal(2950m, composition.TotalTransferred); // received − fee
    }

    [Fact]
    public void AmountPaidWithDiscount_ReducesRentAndPreservesThirdPartyCharges()
    {
        var composition = FinancialCalculator.Calculate(2500m, 450m, 120m, 2970m, 10m); // 100 discount

        Assert.Equal(2400m, composition.Rent);
        Assert.Equal(450m, composition.CondominiumFee);
        Assert.Equal(120m, composition.PropertyTax);
        Assert.Equal(240m, composition.AdministrationFee);
        Assert.Equal(2160m, composition.TaxableIncome);
        Assert.Equal(2160m, composition.NetPayout);
        Assert.Equal(2970m, composition.TotalReceived);
    }

    [Fact]
    public void AmountPaidBelowCharges_ProratesChargesAndZeroesRent()
    {
        var composition = FinancialCalculator.Calculate(2500m, 450m, 120m, 285m, 10m); // 50% of charges

        Assert.Equal(0m, composition.Rent);
        Assert.Equal(225m, composition.CondominiumFee);
        Assert.Equal(60m, composition.PropertyTax);
        Assert.Equal(0m, composition.AdministrationFee);
        Assert.Equal(285m, composition.TotalReceived);
    }

    [Fact]
    public void FeeWithThirdDecimalPlace_RoundsUp()
    {
        // 999.99 × 10% = 99.999 → 100.00 with AwayFromZero per installment.
        var composition = FinancialCalculator.Calculate(999.99m, 0m, 0m, 999.99m, 10m);

        Assert.Equal(999.99m, composition.Rent);
        Assert.Equal(100.00m, composition.AdministrationFee);
        Assert.Equal(899.99m, composition.TaxableIncome);
        Assert.Equal(999.99m, composition.TotalReceived);
    }

    [Fact]
    public void FeePerParcel_DiffersFromFeeOnAnnualTotal()
    {
        // 12 × 100.05 at 10%: per installment 12 × 10.01 = 120.12; on annual total 120.06.
        var perParcel = Enumerable.Range(0, 12)
            .Sum(_ => FinancialCalculator.Calculate(100.05m, 0m, 0m, 100.05m, 10m).AdministrationFee);

        Assert.Equal(120.12m, perParcel);
        Assert.NotEqual(FinancialCalculator.AdministrationFee(12 * 100.05m, 10m), perParcel);
    }

    [Fact]
    public void InformeAndPrestacao_SeparateTaxableIncomeFromThirdPartyCharges()
    {
        // Annual informe: condominium and property tax cannot enter taxable income (IRPF).
        var annualReport = new InformeModel(
            "Locador", null, 2026,
            AluguelBruto: 120000m, Condominios: 36000m, IPTU: 1200m,
            TaxaAdministracao: 12000m, AdditionsReceived: 50m,
            Imoveis: Array.Empty<InformeImovel>());

        Assert.Equal(108000m, annualReport.TaxableIncome); // 120000 − 12000
        Assert.Equal(108050m, annualReport.NetPayout);     // 108000 + 50 late payment
        Assert.Equal(37200m, annualReport.ThirdPartyCharges); // 36000 + 1200
        Assert.Equal(145250m, annualReport.TotalTransferred); // 108000 + 50 + 37200

        // Monthly statement follows the same definition.
        var monthlyStatement = new PrestacaoModel(
            "Locador", "janeiro de 2026",
            AluguelRecebido: 10000m, CondominioRecebido: 3000m, IPTURecebido: 100m,
            TaxaAdministracao: 1000m, AdditionsReceived: 0m,
            TotalAtrasado: 0m, TotalEncargosMora: 0m,
            Imoveis: Array.Empty<PrestacaoImovel>());

        Assert.Equal(9000m, monthlyStatement.TaxableIncome);
        Assert.Equal(9000m, monthlyStatement.NetPayout);
        Assert.Equal(3100m, monthlyStatement.ThirdPartyCharges);
        Assert.Equal(12100m, monthlyStatement.TotalTransferred);
    }
}
