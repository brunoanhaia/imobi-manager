using System.Globalization;

namespace ImobiManager.Api.Common;

/// <summary>Formatação de valores em padrão brasileiro (independente de cultura do host).</summary>
public static class Formato
{
    private static readonly string[] Meses =
    {
        "janeiro", "fevereiro", "março", "abril", "maio", "junho",
        "julho", "agosto", "setembro", "outubro", "novembro", "dezembro"
    };

    private static readonly string[] Unidades =
    {
        "zero", "um", "dois", "três", "quatro", "cinco", "seis", "sete", "oito", "nove",
        "dez", "onze", "doze", "treze", "catorze", "quinze", "dezesseis", "dezessete", "dezoito", "dezenove"
    };

    private static readonly string[] Dezenas =
        { "", "", "vinte", "trinta", "quarenta", "cinquenta", "sessenta", "setenta", "oitenta", "noventa" };

    private static readonly string[] Centenas =
        { "", "cento", "duzentos", "trezentos", "quatrocentos", "quinhentos", "seiscentos", "setecentos", "oitocentos", "novecentos" };

    private static string Numero(decimal valor)
    {
        var s = valor.ToString("N2", CultureInfo.InvariantCulture);
        return s.Replace(",", "#").Replace(".", ",").Replace("#", ".");
    }

    /// <summary>R$ 1.500,00 — ponto para milhar, vírgula para decimais.</summary>
    public static string Brl(decimal valor) => $"R$ {Numero(valor)}";

    /// <summary>10,00% — padrão brasileiro, independente de InvariantGlobalization.</summary>
    public static string Percentual(decimal valor) => $"{Numero(valor)}%";

    /// <summary>03 de dezembro de 2026.</summary>
    public static string DataExtenso(DateOnly data)
        => $"{data.Day} de {Meses[data.Month - 1]} de {data.Year}";

    /// <summary>Nome do mês em português (1 = janeiro).</summary>
    public static string NomeMes(int mes) => Meses[mes - 1];

    /// <summary>Número inteiro por extenso em português (0..999.999).</summary>
    public static string NumeroExtenso(int n)
    {
        if (n < 0) return n.ToString(CultureInfo.InvariantCulture);
        if (n < 20) return Unidades[n];
        if (n < 100)
        {
            var dezena = Dezenas[n / 10];
            return n % 10 == 0 ? dezena : $"{dezena} e {Unidades[n % 10]}";
        }
        if (n < 1000)
        {
            var centena = n == 100 ? "cem" : Centenas[n / 100];
            var resto = n % 100;
            return resto == 0 ? centena : $"{centena} e {NumeroExtenso(resto)}";
        }
        if (n < 1_000_000)
        {
            var milhar = n / 1000;
            var resto = n % 1000;
            var texto = milhar == 1 ? "mil" : $"{NumeroExtenso(milhar)} mil";
            if (resto == 0) return texto;
            return resto < 100 || resto % 100 == 0
                ? $"{texto} e {NumeroExtenso(resto)}"
                : $"{texto} {NumeroExtenso(resto)}";
        }
        return n.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Prazo de contrato por extenso (1 mês, N meses).</summary>
    public static string PrazoExtenso(int meses)
        => meses == 1
            ? "1 (um) mês"
            : $"{meses} ({NumeroExtenso(meses)}) meses";
}
