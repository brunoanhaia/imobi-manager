using System.ComponentModel.DataAnnotations;
using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Dtos;

public record VistoriaItemDto(
    [Required, MaxLength(80)] string Comodo,
    [Required] string Descricao
);

public record CreateVistoriaDto(
    [EnumDataType(typeof(VistoriaTipo))] VistoriaTipo Tipo,
    DateOnly Data,
    string? ObservacoesGerais,
    [MaxLength(150)] string? AcompanhanteLocatario,
    [Required] List<VistoriaItemDto> Itens
);

public record RealizarVistoriaDto(
    string? ObservacoesGerais,
    [MaxLength(150)] string? AcompanhanteLocatario
);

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
