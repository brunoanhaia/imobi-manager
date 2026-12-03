namespace ImobiManager.Api.Common;

/// <summary>Formatação de valores em padrão brasileiro (independente de cultura do host).</summary>
public static class Formato
{
    private static readonly string[] Meses =
    {
        "janeiro", "fevereiro", "março", "abril", "maio", "junho",
        "julho", "agosto", "setembro", "outubro", "novembro", "dezembro"
    };

    /// <summary>R$ 1.500,00 — ponto para milhar, vírgula para decimais.</summary>
    public static string Brl(decimal valor)
    {
        var s = valor.ToString("N2", System.Globalization.CultureInfo.InvariantCulture);
        s = s.Replace(",", "#").Replace(".", ",").Replace("#", ".");
        return $"R$ {s}";
    }

    /// <summary>03 de dezembro de 2026.</summary>
    public static string DataExtenso(DateOnly data)
        => $"{data.Day} de {Meses[data.Month - 1]} de {data.Year}";

    /// <summary>Nome do mês em português (1 = janeiro).</summary>
    public static string NomeMes(int mes) => Meses[mes - 1];

    /// <summary>1..12 por extenso, para textos de contrato.</summary>
    public static string NumeroExtenso(int n) => n switch
    {
        1 => "um", 2 => "dois", 3 => "três", 4 => "quatro", 5 => "cinco",
        6 => "seis", 7 => "sete", 8 => "oito", 9 => "nove", 10 => "dez",
        11 => "onze", 12 => "doze",
        _ => n.ToString()
    };

    /// <summary>Prazo de contrato por extenso (1 mês, N meses).</summary>
    public static string PrazoExtenso(int meses)
        => meses == 1
            ? "1 (um) mês"
            : $"{meses} ({NumeroExtenso(Math.Min(meses, 12))}{(meses > 12 ? " e mais" : "")}) meses";
}
