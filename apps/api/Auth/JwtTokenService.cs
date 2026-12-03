using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ImobiManager.Api.Domain;
using Microsoft.Extensions.Options;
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

public class JwtTokenService(IOptions<JwtOptions> options) : IJwtTokenService
{
    public string GerarToken(Usuario usuario)
    {
        var opts = options.Value;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(opts.Secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
            new("nome", usuario.Nome),
            new(ClaimTypes.Email, usuario.Email),
            new(ClaimTypes.Role, usuario.Role.ToString())
        };

        var token = new JwtSecurityToken(
            issuer: opts.Emissor,
            audience: opts.Emissor,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(opts.ExpiracaoHoras),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
