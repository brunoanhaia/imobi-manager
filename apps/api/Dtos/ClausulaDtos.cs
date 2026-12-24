using System.ComponentModel.DataAnnotations;
using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Dtos;

public record ClausulaDto(
    int Id,
    string Titulo,
    string Texto,
    int Ordem,
    bool Ativa,
    int Versao,
    DateTime AtualizadoEm
);

public record CreateUpdateClausulaDto(
    [Required, MaxLength(150)] string Titulo,
    [Required] string Texto,
    int Ordem,
    bool Ativa
);
