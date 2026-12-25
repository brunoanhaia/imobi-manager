using System.Globalization;
using System.Security.Claims;

namespace ImobiManager.Api.Auth;

/// <summary>
/// Claims and checks used to revoke issued JWTs: the token version claim must
/// match the user's current <see cref="Domain.Usuario.TokenVersion"/> and the
/// user must still be active (re-checked on every authenticated request).
/// </summary>
public static class SessionToken
{
    public const string VersionClaim = "ver";

    // The handler maps "sub" → NameIdentifier (MapInboundClaims=true); the fallback covers the mapping disabled.
    public static int? UserId(ClaimsPrincipal? principal) =>
        int.TryParse(
            principal?.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal?.FindFirstValue("sub"),
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out var id)
            ? id
            : null;

    public static bool IsCurrent(ClaimsPrincipal? principal, int tokenVersion, bool ativo) =>
        ativo &&
        int.TryParse(
            principal?.FindFirstValue(VersionClaim),
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out var version) &&
        version == tokenVersion;
}
