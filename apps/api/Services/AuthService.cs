using System.Data;
using System.Net.Mail;
using System.Text;
using ImobiManager.Api.Auth;
using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace ImobiManager.Api.Services;

public class AuthService(AppDbContext db, IJwtTokenService jwt, IMemoryCache cache)
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutWindow = TimeSpan.FromMinutes(15);
    private static readonly string DummyPasswordHash = BCrypt.Net.BCrypt.HashPassword("invalid-password-placeholder");

    public async Task<LoginResponse> LoginAsync(LoginRequest request)
    {
        var email = (request.Email ?? string.Empty).Trim().ToLowerInvariant();
        var cacheKey = $"login:fail:{email}";
        if (cache.Get<int>(cacheKey) >= MaxFailedAttempts)
            throw new TooManyRequestsException("Muitas tentativas de login. Tente novamente mais tarde.");

        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Email == email);
        var passwordValid = BCrypt.Net.BCrypt.Verify(request.Senha ?? string.Empty, usuario?.SenhaHash ?? DummyPasswordHash);
        if (usuario is null || !passwordValid || !usuario.Ativo)
        {
            var attempts = cache.Get<int>(cacheKey) + 1;
            cache.Set(cacheKey, attempts, new MemoryCacheEntryOptions
            {
                Size = 1,
                AbsoluteExpirationRelativeToNow = LockoutWindow
            });
            if (attempts >= MaxFailedAttempts)
                throw new TooManyRequestsException("Muitas tentativas de login. Tente novamente mais tarde.");
            throw new UnauthorizedException("E-mail ou senha inválidos.");
        }

        cache.Remove(cacheKey);
        var token = jwt.GerarToken(usuario);
        return new LoginResponse(token, new UsuarioLogadoDto(usuario.Id, usuario.Nome, usuario.Email, usuario.Role.ToString()));
    }
}

public class UsuarioService(AppDbContext db)
{
    private const int NomeMaxLength = 150;
    private const int EmailMaxLength = 200;
    private const int SenhaMinLength = 12;
    private const int SenhaMaxLength = 72;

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
        if (string.IsNullOrEmpty(senha) || senha.Length < SenhaMinLength || senha.Length > SenhaMaxLength
            || !senha.Any(char.IsLower) || !senha.Any(char.IsUpper)
            || !senha.Any(char.IsDigit) || !senha.Any(c => !char.IsLetterOrDigit(c)))
            throw new ValidationException(
                "A senha deve ter entre 12 e 72 caracteres, com letras maiúsculas, minúsculas, número e caractere especial.");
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
        // Serializable + retrying execution strategy: the last-active-Admin check, the update and the
        // TokenVersion bump form one atomic unit. PostgreSQL may abort one of two concurrent admin edits
        // with a serialization failure; the strategy re-runs the delegate against the committed state.
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var usuario = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id)
                ?? throw new NotFoundException("Usuário não encontrado.");

            var nome = ValidarNome(dto.Nome);
            var role = ParseRole(dto.Role);

            // Keep at least one active Admin: the last one cannot be demoted or deactivated.
            var desativaOuRebaixa = role != UsuarioRole.Admin || !dto.Ativo;
            if (usuario.Role == UsuarioRole.Admin && usuario.Ativo && desativaOuRebaixa
                && !await db.Usuarios.AnyAsync(u => u.Id != id && u.Role == UsuarioRole.Admin && u.Ativo))
                throw new ConflictException("Não é possível desativar ou rebaixar o único Admin ativo.");

            // One statement: the protected fields and the revocation bump become visible together, so a
            // concurrent sign-in never sees the new version paired with the old role or activation.
            // Ordinary profile updates leave TokenVersion untouched.
            var revoga = usuario.Role != role || (usuario.Ativo && !dto.Ativo);
            if (revoga)
                await db.Usuarios.Where(u => u.Id == id).ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.Nome, nome)
                    .SetProperty(u => u.Role, role)
                    .SetProperty(u => u.Ativo, dto.Ativo)
                    .SetProperty(u => u.TokenVersion, u => u.TokenVersion + 1));
            else
                await db.Usuarios.Where(u => u.Id == id).ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.Nome, nome)
                    .SetProperty(u => u.Role, role)
                    .SetProperty(u => u.Ativo, dto.Ativo));

            await tx.CommitAsync();
            return new UsuarioDto(usuario.Id, nome, usuario.Email, role.ToString(), dto.Ativo, usuario.CriadoEm);
        });
    }

    public async Task TrocarSenhaAsync(int id, TrocarSenhaDto dto)
    {
        if (!await db.Usuarios.AnyAsync(u => u.Id == id))
            throw new NotFoundException("Usuário não encontrado.");
        ValidarSenha(dto.NovaSenha);
        var senhaHash = BCrypt.Net.BCrypt.HashPassword(dto.NovaSenha);
        // One statement: the new hash and the revocation bump become visible together.
        await db.Usuarios.Where(u => u.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(u => u.SenhaHash, senhaHash)
            .SetProperty(u => u.TokenVersion, u => u.TokenVersion + 1));
    }
}
