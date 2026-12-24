using System.ComponentModel.DataAnnotations;

namespace ImobiManager.Api.Dtos;

public record LoginRequest(string Email, string Senha);

public record UsuarioLogadoDto(int Id, string Nome, string Email, string Role);

public record LoginResponse(string Token, UsuarioLogadoDto Usuario);

public record UsuarioDto(int Id, string Nome, string Email, string Role, bool Ativo, DateTime CriadoEm);

public record CreateUsuarioDto(
    [Required, MaxLength(150)] string Nome,
    [Required, EmailAddress, MaxLength(200)] string Email,
    [Required] string Senha,
    string Role
);

public record UpdateUsuarioDto([Required, MaxLength(150)] string Nome, string Role, bool Ativo);

public record TrocarSenhaDto([Required] string NovaSenha);
