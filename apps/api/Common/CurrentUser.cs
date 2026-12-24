using System.Security.Claims;
using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Common;

public interface ICurrentUser
{
    int Id { get; }
    string Nome { get; }
    string Email { get; }
    UsuarioRole Role { get; }
}

/// <summary>Acesso ao usuário autenticado atual (claims do JWT).</summary>
public class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    // O handler remapeia "sub" → NameIdentifier (MapInboundClaims=true); o fallback cobre o mapa desligado.
    public int Id =>
        int.TryParse(
            Principal?.FindFirstValue(ClaimTypes.NameIdentifier) ?? Principal?.FindFirstValue("sub"),
            out var id)
            ? id
            : 0;

    public string Nome => Principal?.FindFirstValue("nome") ?? string.Empty;
    public string Email => Principal?.FindFirstValue(ClaimTypes.Email) ?? string.Empty;

    public UsuarioRole Role =>
        Principal?.FindFirstValue(ClaimTypes.Role) switch
        {
            "Admin" => UsuarioRole.Admin,
            "Financeiro" => UsuarioRole.Financeiro,
            "Corretor" => UsuarioRole.Corretor,
            var outra => throw new InvalidOperationException(
                $"Claim de perfil ausente ou inválida no token: '{outra ?? "(ausente)"}'.")
        };
}

public static class CurrentUserExtensions
{
    public static IServiceCollection AddCurrentUser(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        return services;
    }
}
