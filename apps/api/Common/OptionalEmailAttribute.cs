using System.ComponentModel.DataAnnotations;
using System.Net.Mail;

namespace ImobiManager.Api.Common;

/// <summary>Optional e-mail: blank passes (services normalize it to null) and filled values must be valid.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class OptionalEmailAttribute : ValidationAttribute
{
    public OptionalEmailAttribute() => ErrorMessage = "E-mail inválido.";

    public override bool IsValid(object? value)
        => value is not string email || string.IsNullOrWhiteSpace(email) || IsValidEmail(email);

    public static bool IsValidEmail(string email)
    {
        email = email.Trim();
        return MailAddress.TryCreate(email, out var parsed)
            && string.Equals(parsed.Address, email, StringComparison.OrdinalIgnoreCase)
            && parsed.Host.Contains('.');
    }
}
