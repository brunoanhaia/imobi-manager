using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Dtos;

public record VistoriaItemDto(string Comodo, string Descricao);

public record CreateVistoriaDto(
    VistoriaTipo Tipo,
    DateOnly Data,
    string? ObservacoesGerais,
    string? AcompanhanteLocatario,
    List<VistoriaItemDto> Itens
);

public record RealizarVistoriaDto(string? ObservacoesGerais, string? AcompanhanteLocatario);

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
