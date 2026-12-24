namespace ImobiManager.Api.Common;

/// <summary>
/// CORS allow-list resolved from configuration (<c>Cors:Origens</c>).
/// The base appsettings.json carries no origins, so production must list its own
/// HTTPS origins via <c>Cors__Origens__0</c> (RNF-SEG-05).
/// </summary>
public static class CorsOrigins
{
    public static readonly string[] AllowedMethods = ["GET", "POST", "PUT", "DELETE"];
    public static readonly string[] AllowedHeaders = ["Authorization", "Content-Type", "X-Api-Token"];

    public static string[] Resolve(string[]? configured, bool isProduction)
    {
        var origins = configured ?? [];
        if (!isProduction)
            return origins;

        if (origins.Length == 0)
            throw new InvalidOperationException(
                "Cors:Origens is empty. Set Cors__Origens__0=https://your-panel.example.com in production.");

        foreach (var origin in origins)
        {
            if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                throw new InvalidOperationException(
                    $"Cors:Origens contains '{origin}': production origins must be absolute HTTPS URLs.");
        }

        return origins;
    }
}
