using System.Net.Mail;
using System.Text;
using ImobiManager.Api.Auth;
using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ImobiManager.Api.Services;

public class AuthService(AppDbContext db, IJwtTokenService jwt, IOptions<JwtOptions> jwtOptions)
{
    public async Task<LoginResponse> LoginAsync(LoginRequest request)
    {
        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Email == request.Email.Trim().ToLower());
        if (usuario is null || !BCrypt.Net.BCrypt.Verify(request.Senha, usuario.SenhaHash))
            throw new ValidationException("E-mail ou senha inválidos.");
        if (!usuario.Ativo)
            throw new ValidationException("Usuário desativado. Contate o administrador.");

        var token = jwt.GerarToken(usuario);
        return new LoginResponse(token, new UsuarioLogadoDto(usuario.Id, usuario.Nome, usuario.Email, usuario.Role.ToString()));
    }
}

public class UsuarioService(AppDbContext db)
{
    private const int NomeMaxLength = 150;
    private const int EmailMaxLength = 200;
    private const int SenhaMinLength = 8;
    private const int SenhaMaxBytes = 72; // BCrypt truncates beyond 72 bytes

    private static UsuarioDto ToDto(Usuario u) =>
        new(u.Id, u.Nome, u.Email, u.Role.ToString(), u.Ativo, u.CriadoEm);

    // Accept only the canonical profile names (Admin, Corretor, Financeiro):
    // numeric strings ("999", "1,2") and undefined values are rejected.
    internal static UsuarioRole ParseRole(string? role)
    {
        var nome = role?.Trim();
        if (nome is null || !Enum.TryParse<UsuarioRole>(nome, ignoreCase: true, out var parsed)
            || !Enum.IsDefined(parsed)
            || !string.Equals(parsed.ToString(), nome, StringComparison.OrdinalIgnoreCase))
            throw new ValidationException("Perfil inválido.");
        return parsed;
    }

    internal static string ValidarNome(string? nome)
    {
        var limpo = nome?.Trim() ?? string.Empty;
        if (limpo.Length == 0)
            throw new ValidationException("Nome é obrigatório.");
        if (limpo.Length > NomeMaxLength)
            throw new ValidationException($"Nome deve ter no máximo {NomeMaxLength} caracteres.");
        return limpo;
    }

    internal static string ValidarEmail(string? email)
    {
        var limpo = email?.Trim().ToLowerInvariant() ?? string.Empty;
        if (limpo.Length == 0 || limpo.Length > EmailMaxLength
            || !MailAddress.TryCreate(limpo, out var parsed)
            || !string.Equals(parsed.Address, limpo, StringComparison.OrdinalIgnoreCase)
            || !parsed.Host.Contains('.'))
            throw new ValidationException("E-mail inválido.");
        return limpo;
    }

    internal static void ValidarSenha(string? senha)
    {
        if (string.IsNullOrWhiteSpace(senha) || senha.Length < SenhaMinLength)
            throw new ValidationException($"A senha deve ter pelo menos {SenhaMinLength} caracteres.");
        if (Encoding.UTF8.GetByteCount(senha) > SenhaMaxBytes)
            throw new ValidationException($"A senha deve ter no máximo {SenhaMaxBytes} bytes.");
    }

    public async Task<IReadOnlyList<UsuarioDto>> ListarAsync()
        => await db.Usuarios.OrderBy(u => u.Nome).Select(u => ToDto(u)).ToListAsync();

    public async Task<UsuarioDto> CriarAsync(CreateUsuarioDto dto)
    {
        var nome = ValidarNome(dto.Nome);
        var email = ValidarEmail(dto.Email);
        ValidarSenha(dto.Senha);
        var role = ParseRole(dto.Role);

        if (await db.Usuarios.AnyAsync(u => u.Email == email))
            throw new ConflictException("Já existe um usuário com este e-mail.");

        var usuario = new Usuario
        {
            Nome = nome,
            Email = email,
            SenhaHash = BCrypt.Net.BCrypt.HashPassword(dto.Senha),
            Role = role,
            Ativo = true
        };
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();
        return ToDto(usuario);
    }

    public async Task<UsuarioDto> AtualizarAsync(int id, UpdateUsuarioDto dto)
    {
        var usuario = await db.Usuarios.FindAsync(id)
            ?? throw new NotFoundException("Usuário não encontrado.");

        var nome = ValidarNome(dto.Nome);
        var role = ParseRole(dto.Role);

        // Keep at least one active Admin: the last one cannot be demoted or deactivated.
        // ponytail: check-then-write has a TOCTOU race under concurrent updates; fine for single-admin usage, cover with a DB constraint/serializable transaction if concurrent admin edits become real.
        var desativaOuRebaixa = role != UsuarioRole.Admin || !dto.Ativo;
        if (usuario.Role == UsuarioRole.Admin && usuario.Ativo && desativaOuRebaixa
            && !await db.Usuarios.AnyAsync(u => u.Id != id && u.Role == UsuarioRole.Admin && u.Ativo))
            throw new ConflictException("Não é possível desativar ou rebaixar o único Admin ativo.");

        // Revokes every token issued before a role change or deactivation.
        // Atomic increment so concurrent updates cannot overwrite each other's bump.
        if (usuario.Role != role || (usuario.Ativo && !dto.Ativo))
            await db.Usuarios.Where(u => u.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.TokenVersion, u => u.TokenVersion + 1));
        usuario.Nome = nome;
        usuario.Role = role;
        usuario.Ativo = dto.Ativo;
        await db.SaveChangesAsync();
        return ToDto(usuario);
    }

    public async Task TrocarSenhaAsync(int id, TrocarSenhaDto dto)
    {
        var usuario = await db.Usuarios.FindAsync(id)
            ?? throw new NotFoundException("Usuário não encontrado.");
        ValidarSenha(dto.NovaSenha);
        usuario.SenhaHash = BCrypt.Net.BCrypt.HashPassword(dto.NovaSenha);
        // Atomic increment revokes every token issued under the previous password.
        await db.Usuarios.Where(u => u.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.TokenVersion, u => u.TokenVersion + 1));
        await db.SaveChangesAsync();
    }
}
