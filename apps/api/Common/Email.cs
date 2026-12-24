using System.Net.Mail;

namespace ImobiManager.Api.Common;

/// <summary>E-mail address helpers.</summary>
public static class Email
{
    /// <summary>
    /// True only for one bare address (<c>local@dominio</c>): no display name, no separators
    /// (<c>, ;</c>), no quotes/angle brackets and no CR/LF. MailMessage treats commas as a
    /// recipient list, so anything else could forward a message to a third party.
    /// </summary>
    public static bool EnderecoUnicoValido(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor) || valor.Length > 200) return false;
        if (valor.Any(c => c is ',' or ';' or '<' or '>' or '"' or '(' or ')' or '\r' or '\n' || char.IsWhiteSpace(c)))
            return false;
        return MailAddress.TryCreate(valor, out var endereco)
            && endereco.Address == valor
            && endereco.DisplayName.Length == 0;
    }
}
