namespace ImobiManager.Api.Dtos;

public record LoginRequest(string Email, string Senha);

public record UsuarioLogadoDto(int Id, string Nome, string Email, string Role);

public record LoginResponse(string Token, UsuarioLogadoDto Usuario);

public record UsuarioDto(int Id, string Nome, string Email, string Role, bool Ativo, DateTime CriadoEm);

public record CreateUsuarioDto(string Nome, string Email, string Senha, string Role);

public record UpdateUsuarioDto(string Nome, string Role, bool Ativo);

public record TrocarSenhaDto(string NovaSenha);
