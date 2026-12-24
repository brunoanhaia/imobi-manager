using ImobiManager.Api.Auth;
using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ImobiManager.Api.Services;

public class AuthService(
    AppDbContext db,
    IJwtTokenService jwt,
    IOptions<JwtOptions> jwtOptions,
    LoginThrottle throttle)
{
    public async Task<LoginResponse> LoginAsync(LoginRequest request)
    {
        var email = request.Email.Trim().ToLower();
        if (throttle.IsLockedOut(email))
            throw new TooManyRequestsException("Muitas tentativas de login. Tente novamente em alguns minutos.");

        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Email == email);
        if (usuario is null || !BCrypt.Net.BCrypt.Verify(request.Senha, usuario.SenhaHash))
        {
            throttle.RegisterFailure(email);
            throw new ValidationException("E-mail ou senha inválidos.");
        }
        if (!usuario.Ativo)
            throw new ValidationException("Usuário desativado. Contate o administrador.");

        throttle.Reset(email);
        var token = jwt.GerarToken(usuario);
        return new LoginResponse(token, new UsuarioLogadoDto(usuario.Id, usuario.Nome, usuario.Email, usuario.Role.ToString()));
    }
}

public class UsuarioService(AppDbContext db)
{
    private static UsuarioDto ToDto(Usuario u) =>
        new(u.Id, u.Nome, u.Email, u.Role.ToString(), u.Ativo, u.CriadoEm);

    public async Task<IReadOnlyList<UsuarioDto>> ListarAsync()
        => await db.Usuarios.OrderBy(u => u.Nome).Select(u => ToDto(u)).ToListAsync();

    public async Task<UsuarioDto> CriarAsync(CreateUsuarioDto dto)
    {
        var email = dto.Email.Trim().ToLower();
        if (await db.Usuarios.AnyAsync(u => u.Email == email))
            throw new ConflictException("Já existe um usuário com este e-mail.");
        if (!Enum.TryParse<UsuarioRole>(dto.Role, out var role) || !new[] { UsuarioRole.Admin, UsuarioRole.Corretor, UsuarioRole.Financeiro }.Contains(role))
            throw new ValidationException("Perfil inválido.");
        if (dto.Senha.Length < 8)
            throw new ValidationException("A senha deve ter pelo menos 8 caracteres.");

        var usuario = new Usuario
        {
            Nome = dto.Nome.Trim(),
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

        usuario.Nome = dto.Nome.Trim();
        if (!Enum.TryParse<UsuarioRole>(dto.Role, out var role))
            throw new ValidationException("Perfil inválido.");
        usuario.Role = role;
        usuario.Ativo = dto.Ativo;
        await db.SaveChangesAsync();
        return ToDto(usuario);
    }

    public async Task TrocarSenhaAsync(int id, TrocarSenhaDto dto)
    {
        var usuario = await db.Usuarios.FindAsync(id)
            ?? throw new NotFoundException("Usuário não encontrado.");
        if (dto.NovaSenha.Length < 8)
            throw new ValidationException("A senha deve ter pelo menos 8 caracteres.");
        usuario.SenhaHash = BCrypt.Net.BCrypt.HashPassword(dto.NovaSenha);
        await db.SaveChangesAsync();
    }
}
