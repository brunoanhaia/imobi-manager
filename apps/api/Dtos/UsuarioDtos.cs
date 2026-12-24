using System.ComponentModel.DataAnnotations;

namespace ImobiManager.Api.Dtos;

public record LoginRequest(
    [param: Required, EmailAddress, MaxLength(200)] string Email,
    [param: Required, MaxLength(72)] string Senha);

public record UsuarioLogadoDto(int Id, string Nome, string Email, string Role);

public record LoginResponse(string Token, UsuarioLogadoDto Usuario);

public record UsuarioDto(int Id, string Nome, string Email, string Role, bool Ativo, DateTime CriadoEm);

public record CreateUsuarioDto(
    [param: Required, MaxLength(150)] string Nome,
    [param: Required, EmailAddress, MaxLength(200)] string Email,
    [param: Required, MinLength(12), MaxLength(72)] string Senha,
    [param: Required, MaxLength(20)] string Role);

public record UpdateUsuarioDto(
    [param: Required, MaxLength(150)] string Nome,
    [param: Required, MaxLength(20)] string Role,
    bool Ativo);

public record TrocarSenhaDto(
    [param: Required, MinLength(12), MaxLength(72)] string NovaSenha);
