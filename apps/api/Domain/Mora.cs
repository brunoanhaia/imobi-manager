namespace ImobiManager.Api.Domain;

/// <summary>
/// Encargos moratórios (B6): multa de 10% + juros de 1% ao mês pro rata die,
/// como pactuado na cláusula DO VALOR E DO PAGAMENTO do contrato (Lei 8.245/91, art. 9º §2º).
/// </summary>
public static class Mora
{
    private const decimal MultaPercentual = 0.10m;
    private const decimal JurosMensalPercentual = 0.01m;

    /// <summary>Dias de atraso (0 se não venceu).</summary>
    public static int DiasAtraso(DateOnly vencimento, DateOnly hoje)
        => vencimento >= hoje ? 0 : hoje.DayNumber - vencimento.DayNumber;

    /// <summary>Multa moratória fixa de 10% sobre o valor devido.</summary>
    public static decimal Multa(decimal valorDevido)
        => Math.Round(valorDevido * MultaPercentual, 2, MidpointRounding.AwayFromZero);

    /// <summary>Juros de 1% ao mês, pro rata die (dias ÷ 30).</summary>
    public static decimal Juros(decimal valorDevido, int diasAtraso)
        => diasAtraso <= 0
            ? 0
            : Math.Round(valorDevido * JurosMensalPercentual * diasAtraso / 30m, 2, MidpointRounding.AwayFromZero);

    /// <summary>Total de encargos moratórios de uma mensalidade atrasada.</summary>
    public static (int Dias, decimal Multa, decimal Juros) Calcular(DateOnly vencimento, decimal valorDevido, DateOnly hoje)
    {
        var dias = DiasAtraso(vencimento, hoje);
        if (dias <= 0) return (0, 0m, 0m);
        if (valorDevido <= 0) return (dias, 0m, 0m);
        return (dias, Multa(valorDevido), Juros(valorDevido, dias));
    }
}
