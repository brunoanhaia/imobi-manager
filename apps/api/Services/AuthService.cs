using System.Data;
using System.Net;
using System.Net.Mail;
using System.Text;
using ImobiManager.Api.Auth;
using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ImobiManager.Api.Services;

public class AuthService(AppDbContext db, IJwtTokenService jwt, LoginThrottle throttle)
{
    private static readonly string DummyPasswordHash = BCrypt.Net.BCrypt.HashPassword("invalid-password-placeholder");

    public async Task<LoginResponse> LoginAsync(LoginRequest request, string? clientIp)
    {
        var email = UsuarioService.ValidarEmail(request.Email);
        var key = LoginThrottle.Key(email, clientIp);
        // Reserve an in-flight slot before BCrypt: concurrent attempts for the same (account + IP)
        // cannot all pass the lockout guard before the fifth failure is registered.
        if (!throttle.TryBeginAttempt(key, DateTimeOffset.UtcNow))
            throw new TooManyRequestsException("Muitas tentativas de login. Tente novamente mais tarde.");

        var completed = false;
        try
        {
            var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Email == email);
            var passwordValid = BCrypt.Net.BCrypt.Verify(request.Senha ?? string.Empty, usuario?.SenhaHash ?? DummyPasswordHash);
            if (usuario is null || !passwordValid || !usuario.Ativo)
            {
                completed = true;
                var attempts = throttle.RegisterFailure(key, DateTimeOffset.UtcNow);
                if (attempts >= LoginThrottle.MaxFailedAttempts)
                    throw new TooManyRequestsException("Muitas tentativas de login. Tente novamente mais tarde.");
                throw new UnauthorizedException("E-mail ou senha inválidos.");
            }

            throttle.Reset(key);
            completed = true;
            var token = jwt.GerarToken(usuario);
            return new LoginResponse(token, new UsuarioLogadoDto(usuario.Id, usuario.Nome, usuario.Email, usuario.Role.ToString()));
        }
        catch
        {
            if (!completed) throttle.ReleaseAttempt(key);
            throw;
        }
    }
}

/// <summary>Process-local, per-(account + client IP) login lockout with atomic failure counting.</summary>
public sealed class LoginThrottle
{
    public const int MaxFailedAttempts = 5;
    internal const int MaxEntries = 10_000;
    private static readonly TimeSpan LockoutWindow = TimeSpan.FromMinutes(15);

    private sealed class State
    {
        public int Count;
        public int InFlight;
        public DateTimeOffset ExpiresAt;
        public DateTimeOffset? LockedUntil;
    }

    private readonly object _gate = new();
    private readonly Dictionary<string, State> _states = new(StringComparer.Ordinal);
    private DateTimeOffset _nextPruneAt = DateTimeOffset.MinValue;

    internal int Count
    {
        get
        {
            lock (_gate) return _states.Count;
        }
    }

    public static string Key(string normalizedEmail, string? clientIp)
    {
        var ip = "anon";
        if (!string.IsNullOrWhiteSpace(clientIp) && IPAddress.TryParse(clientIp, out var address))
        {
            if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
            ip = address.ToString();
        }
        return $"{normalizedEmail}|{ip}";
    }

    public bool IsLocked(string key, DateTimeOffset now)
    {
        lock (_gate)
        {
            if (!_states.TryGetValue(key, out var state)) return false;
            if (state.LockedUntil is { } locked && locked > now) return true;
            if (state.LockedUntil is not null || state.ExpiresAt <= now)
            {
                if (state.InFlight == 0) _states.Remove(key);
                else
                {
                    state.Count = 0;
                    state.LockedUntil = null;
                    state.ExpiresAt = now + LockoutWindow;
                }
            }
            return false;
        }
    }

    /// <summary>Reserves one in-flight attempt unless the pair is locked or already at the limit.</summary>
    public bool TryBeginAttempt(string key, DateTimeOffset now)
    {
        lock (_gate)
        {
            var state = GetOrCreateLocked(key, now);
            if (state.LockedUntil is { } locked && locked > now) return false;
            if (state.LockedUntil is not null || state.ExpiresAt <= now)
            {
                state.Count = 0;
                state.LockedUntil = null;
                state.ExpiresAt = now + LockoutWindow;
            }
            if (state.Count + state.InFlight >= MaxFailedAttempts) return false;
            state.InFlight++;
            return true;
        }
    }

    public int RegisterFailure(string key, DateTimeOffset now)
    {
        lock (_gate)
        {
            var state = GetOrCreateLocked(key, now);
            if (state.InFlight > 0) state.InFlight--;
            if (state.LockedUntil is { } locked && locked > now)
                return MaxFailedAttempts;
            if (state.LockedUntil is not null || state.ExpiresAt <= now)
            {
                state.Count = 0;
                state.LockedUntil = null;
                state.ExpiresAt = now + LockoutWindow;
            }
            state.Count++;
            if (state.Count >= MaxFailedAttempts)
            {
                state.LockedUntil = now + LockoutWindow;
                state.ExpiresAt = state.LockedUntil.Value;
            }
            return state.Count;
        }
    }

    public void ReleaseAttempt(string key)
    {
        lock (_gate)
        {
            if (!_states.TryGetValue(key, out var state) || state.InFlight == 0) return;
            state.InFlight--;
            if (state.InFlight == 0 && state.Count == 0) _states.Remove(key);
        }
    }

    public void Reset(string key)
    {
        lock (_gate) _states.Remove(key);
    }

    public void ResetAccount(string normalizedEmail)
    {
        var prefix = $"{normalizedEmail}|";
        lock (_gate)
        {
            foreach (var key in _states.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToArray())
                _states.Remove(key);
        }
    }

    private State GetOrCreateLocked(string key, DateTimeOffset now)
    {
        if (_states.TryGetValue(key, out var state)) return state;
        if (_states.Count >= MaxEntries) PruneLocked(now);
        state = new State { ExpiresAt = now + LockoutWindow };
        _states[key] = state;
        return state;
    }

    // ponytail: bounded map; under an email-flood attack eviction may drop a lockout, with the per-IP limiter as front line.
    private void PruneLocked(DateTimeOffset now)
    {
        if (now >= _nextPruneAt)
        {
            foreach (var pair in _states.ToArray())
                if (pair.Value.InFlight == 0 && pair.Value.ExpiresAt <= now
                    && (pair.Value.LockedUntil is not { } locked || locked <= now))
                    _states.Remove(pair.Key);
            _nextPruneAt = now.AddMinutes(1);
        }
        while (_states.Count >= MaxEntries)
        {
            var key = _states.FirstOrDefault(pair => pair.Value.InFlight == 0
                && (pair.Value.LockedUntil is null || pair.Value.LockedUntil <= now)).Key;
            if (key is null) break;
            _states.Remove(key);
        }
    }
}

public class UsuarioService(AppDbContext db, LoginThrottle throttle)
{
    private const int NomeMaxLength = 150;
    private const int EmailMaxLength = 200;
    private const int SenhaMinLength = 12;
    private const int SenhaMaxLength = 72;
    private const int SenhaMaxBytes = 72;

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
            || Encoding.UTF8.GetByteCount(senha) > SenhaMaxBytes
            || !senha.Any(char.IsLower) || !senha.Any(char.IsUpper)
            || !senha.Any(char.IsDigit) || !senha.Any(c => !char.IsLetterOrDigit(c)))
            throw new ValidationException(
                "A senha deve ter entre 12 e 72 caracteres (máximo de 72 bytes em UTF-8), com letras maiúsculas, minúsculas, número e caractere especial.");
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
        var email = await db.Usuarios.Where(u => u.Id == id).Select(u => u.Email).FirstOrDefaultAsync()
            ?? throw new NotFoundException("Usuário não encontrado.");
        ValidarSenha(dto.NovaSenha);
        var senhaHash = BCrypt.Net.BCrypt.HashPassword(dto.NovaSenha);
        // One statement: the new hash and the revocation bump become visible together.
        await db.Usuarios.Where(u => u.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(u => u.SenhaHash, senhaHash)
            .SetProperty(u => u.TokenVersion, u => u.TokenVersion + 1));
        throttle.ResetAccount(email.Trim().ToLowerInvariant());
    }
}
