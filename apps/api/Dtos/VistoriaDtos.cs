using System.ComponentModel.DataAnnotations;
using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Dtos;

public record VistoriaItemDto(
    [param: Required, MaxLength(80)] string Comodo,
    [param: Required, MaxLength(4000)] string Descricao);

public record CreateVistoriaDto(
    [param: EnumDataType(typeof(VistoriaTipo))] VistoriaTipo Tipo,
    DateOnly Data,
    [param: MaxLength(4000)] string? ObservacoesGerais,
    [param: MaxLength(150)] string? AcompanhanteLocatario,
    [param: Required] List<VistoriaItemDto> Itens
);

public record RealizarVistoriaDto(
    [param: MaxLength(4000)] string? ObservacoesGerais,
    [param: MaxLength(150)] string? AcompanhanteLocatario);

public record VistoriaFotoDto(int Id, string NomeArquivo, int Ordem);

public record VistoriaDto(
    int Id,
    int ContratoId,
    string ContratoNumero,
    string ImovelEndereco,
    string LocatarioNome,
    VistoriaTipo Tipo,
    VistoriaStatus Status,
    DateOnly Data,
    string? ObservacoesGerais,
    string? AcompanhanteLocatario,
    DateTime CriadoEm,
    DateTime? RealizadaEm,
    IReadOnlyList<VistoriaItemDto> Itens,
    IReadOnlyList<VistoriaFotoDto> Fotos
);
