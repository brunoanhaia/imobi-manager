namespace ImobiManager.Api.Domain;

/// <summary>
/// Composição financeira de uma parcela — fonte única para Financeiro, Recibo,
/// Prestação e Informe. Encargos de terceiros (condomínio/IPTU) ficam separados
/// do rendimento tributável (aluguel − taxa de administração).
/// </summary>
public sealed record ComposicaoFinanceira(
    decimal Aluguel,
    decimal Condominio,
    decimal Iptu,
    decimal TaxaAdministracao,
    decimal Acrescimos)
{
    /// <summary>Encargos de terceiros repassados (condomínio + IPTU): não constituem rendimento.</summary>
    public decimal EncargosTerceiros => Condominio + Iptu;

    /// <summary>Rendimento tributável do locador: aluguel efetivo − taxa de administração (IRPF/DIMOB).</summary>
    public decimal RendimentoTributavel => Aluguel - TaxaAdministracao;

    /// <summary>Valor efetivamente recebido do locatário (igual ao ValorPago da baixa, quando informado).</summary>
    public decimal TotalRecebido => Aluguel + Condominio + Iptu + Acrescimos;

    /// <summary>Repasse líquido ao proprietário: rendimento tributável + acréscimos de mora.</summary>
    public decimal RepasseLiquido => RendimentoTributavel + Acrescimos;

    /// <summary>Total transferido ao proprietário: repasse líquido + encargos de terceiros.</summary>
    public decimal TotalRepassado => RepasseLiquido + EncargosTerceiros;
}

/// <summary>
/// Calculadora financeira de domínio (RF-FIN-04). Todo arredondamento é feito
/// por parcela com <see cref="MidpointRounding.AwayFromZero"/>.
/// </summary>
public static class CalculadoraFinanceira
{
    public static decimal Arredondar(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);

    public static decimal TaxaAdministracao(decimal aluguel, decimal taxaPercentual) =>
        Arredondar(aluguel * taxaPercentual / 100m);

    /// <summary>
    /// Apura a composição efetiva da parcela, usando o <paramref name="valorPago"/> da baixa quando houver.
    /// Valor pago acima do devido vira acréscimo (mora/juros); abaixo, o desconto abate o aluguel
    /// (encargos de terceiros têm prioridade e, se nem eles forem cobertos, são rateados).
    /// </summary>
    public static ComposicaoFinanceira Calcular(
        decimal valorAluguel, decimal valorCondominio, decimal valorIptu,
        decimal? valorPago, decimal taxaAdministracaoPercentual)
    {
        var devido = valorAluguel + valorCondominio + valorIptu;
        var recebido = Math.Max(0m, valorPago ?? devido);

        decimal aluguel, condominio, iptu, acrescimos;
        if (recebido >= devido)
        {
            aluguel = valorAluguel;
            condominio = valorCondominio;
            iptu = valorIptu;
            acrescimos = recebido - devido;
        }
        else
        {
            acrescimos = 0m;
            var encargos = valorCondominio + valorIptu;
            if (recebido >= encargos)
            {
                aluguel = recebido - encargos;
                condominio = valorCondominio;
                iptu = valorIptu;
            }
            else
            {
                aluguel = 0m;
                condominio = encargos > 0 ? Arredondar(valorCondominio * recebido / encargos) : 0m;
                iptu = recebido - condominio;
            }
        }

        return new ComposicaoFinanceira(
            aluguel, condominio, iptu,
            TaxaAdministracao(aluguel, taxaAdministracaoPercentual),
            acrescimos);
    }
}
