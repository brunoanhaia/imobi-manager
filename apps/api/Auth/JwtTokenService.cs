using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ImobiManager.Api.Domain;
using Microsoft.IdentityModel.Tokens;

namespace ImobiManager.Api.Auth;

public class JwtOptions
{
    public string Secret { get; set; } = string.Empty;
    public int ExpiracaoHoras { get; set; } = 8;
    public string Emissor { get; set; } = "imobi-manager";
}

public interface IJwtTokenService
{
    string GerarToken(Usuario usuario);
}

/// <summary>Recebe a instância única de JwtOptions registrada no Program (com o secret já validado).</summary>
public class JwtTokenService(JwtOptions options) : IJwtTokenService
{
    public string GerarToken(Usuario usuario)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
            new("nome", usuario.Nome),
            new(ClaimTypes.Email, usuario.Email),
            new(ClaimTypes.Role, usuario.Role.ToString()),
            new(SessionToken.VersionClaim, usuario.TokenVersion.ToString(CultureInfo.InvariantCulture))
        };

        var token = new JwtSecurityToken(
            issuer: options.Emissor,
            audience: options.Emissor,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(options.ExpiracaoHoras),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
