namespace ImobiManager.Api.Domain;

/// <summary>
/// Financial composition of a single installment — single source of truth for Financeiro,
/// receipt, statement and income report. Third-party charges (condominium/property tax) are kept
/// separate from taxable income (rent − administration fee).
/// </summary>
public sealed record ParcelComposition(
    decimal Rent,
    decimal CondominiumFee,
    decimal PropertyTax,
    decimal AdministrationFee,
    decimal Additions)
{
    /// <summary>Third-party charges passed through (condominium + property tax): not income.</summary>
    public decimal ThirdPartyCharges => CondominiumFee + PropertyTax;

    /// <summary>Lessor taxable income: effective rent − administration fee (IRPF/DIMOB).</summary>
    public decimal TaxableIncome => Rent - AdministrationFee;

    /// <summary>Amount actually received from the tenant (equals ValorPago on settlement, when provided).</summary>
    public decimal TotalReceived => Rent + CondominiumFee + PropertyTax + Additions;

    /// <summary>Net payout to the owner: taxable income + late-payment additions.</summary>
    public decimal NetPayout => TaxableIncome + Additions;

    /// <summary>Total transferred to the owner: net payout + third-party charges.</summary>
    public decimal TotalTransferred => NetPayout + ThirdPartyCharges;
}

/// <summary>
/// Domain financial calculator (RF-FIN-04). Every rounding step is performed
/// per installment using <see cref="MidpointRounding.AwayFromZero"/>.
/// </summary>
public static class FinancialCalculator
{
    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static decimal AdministrationFee(decimal rent, decimal feePercentage) =>
        Round(rent * feePercentage / 100m);

    /// <summary>
    /// Computes the effective composition of the installment, using the <paramref name="amountPaid"/>
    /// from settlement when provided. An amount above the due total becomes an addition (late payment/interest);
    /// below it, the discount reduces rent (third-party charges take priority and, if not even they are
    /// covered, are prorated).
    /// </summary>
    public static ParcelComposition Calculate(
        decimal rent, decimal condominiumFee, decimal propertyTax,
        decimal? amountPaid, decimal administrationFeePercentage)
    {
        var due = rent + condominiumFee + propertyTax;
        var received = Math.Max(0m, amountPaid ?? due);

        decimal effectiveRent, condominium, propertyTaxReceived, additions;
        if (received >= due)
        {
            effectiveRent = rent;
            condominium = condominiumFee;
            propertyTaxReceived = propertyTax;
            additions = received - due;
        }
        else
        {
            additions = 0m;
            var charges = condominiumFee + propertyTax;
            if (received >= charges)
            {
                effectiveRent = received - charges;
                condominium = condominiumFee;
                propertyTaxReceived = propertyTax;
            }
            else
            {
                effectiveRent = 0m;
                condominium = charges > 0 ? Round(condominiumFee * received / charges) : 0m;
                propertyTaxReceived = received - condominium;
            }
        }

        return new ParcelComposition(
            effectiveRent, condominium, propertyTaxReceived,
            AdministrationFee(effectiveRent, administrationFeePercentage),
            additions);
    }
}
