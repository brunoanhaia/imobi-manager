using System.ComponentModel.DataAnnotations;
using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Dtos;

public record DocumentoDto(
    int Id,
    int PessoaId,
    DocumentoTipo Tipo,
    string NomeArquivoOriginal,
    string ContentType,
    long TamanhoBytes,
    DocumentoStatus Status,
    string? ObservacaoAnalise,
    DateOnly? Validade,
    DateTime EnviadoEm,
    DateTime? AnalisadoEm,
    string? AnalisadoPorNome
);

/// <summary>Item do checklist de análise cadastral de uma pessoa.</summary>
public record ChecklistItemDto(
    DocumentoTipo Tipo,
    bool Exigido,
    /// <summary>Status do melhor documento do tipo (aprovado > mais recente).</summary>
    DocumentoStatus? Status,
    int? DocumentoId,
    DateOnly? Validade,
    /// <summary>Exigido e sem versão aprovada/válida (bloqueia contrato).</summary>
    bool Pendente
);

public record ChecklistDto(
    int PessoaId,
    string Nome,
    PapelPessoa Papeis,
    IReadOnlyList<ChecklistItemDto> Itens
);

public record AnaliseDocumentoDto(
    [param: EnumDataType(typeof(DocumentoStatus))] DocumentoStatus Status,
    [param: MaxLength(500)] string? Observacao);

public record UploadCampoDto(
    [param: EnumDataType(typeof(DocumentoTipo))] DocumentoTipo Tipo,
    DateOnly? Validade);
