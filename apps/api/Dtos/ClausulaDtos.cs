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
    [param: Required, MaxLength(150)] string Titulo,
    [param: Required, MaxLength(20000)] string Texto,
    [param: Range(0, 100000)] int Ordem,
    bool Ativa);
