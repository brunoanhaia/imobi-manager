using System.Net.Mail;

namespace ImobiManager.Api.Common;

/// <summary>Validates that a value is exactly one plain e-mail address (no recipient lists).</summary>
public static class EmailValidator
{
    public static bool IsSingleAddress(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var trimmed = value.Trim();
        if (trimmed.IndexOfAny([',', ';', '\r', '\n']) >= 0) return false;
        if (!MailAddress.TryCreate(trimmed, out var parsed)) return false;
        return string.Equals(parsed.Address, trimmed, StringComparison.OrdinalIgnoreCase);
    }
}
