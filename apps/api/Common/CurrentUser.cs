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

    public int Id => int.Parse(Principal?.FindFirstValue("sub") ?? "0");
    public string Nome => Principal?.FindFirstValue("nome") ?? string.Empty;
    public string Email => Principal?.FindFirstValue(ClaimTypes.Email) ?? string.Empty;

    public UsuarioRole Role =>
        Principal?.FindFirstValue(ClaimTypes.Role) switch
        {
            "Admin" => UsuarioRole.Admin,
            "Financeiro" => UsuarioRole.Financeiro,
            _ => UsuarioRole.Corretor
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
