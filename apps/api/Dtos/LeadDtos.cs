using System.ComponentModel.DataAnnotations;
using ImobiManager.Api.Common;
using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Dtos;

public record LeadResumoDto(
    int Id,
    string Nome,
    string? Email,
    string? Telefone,
    LeadOrigem Origem,
    int? ImovelId,
    string? ImovelCodigo,
    int? CorretorResponsavelId,
    string? CorretorNome,
    LeadStatus Status,
    DateTime CriadoEm
);

public record InteracaoDto(int Id, string UsuarioNome, DateTime Data, string Texto);

public record LeadDto(
    int Id,
    string Nome,
    string? Email,
    string? Telefone,
    string? Mensagem,
    LeadOrigem Origem,
    int? ImovelId,
    string? ImovelCodigo,
    string? ImovelEndereco,
    int? CorretorResponsavelId,
    string? CorretorNome,
    LeadStatus Status,
    DateTime CriadoEm,
    IReadOnlyList<InteracaoDto> Interacoes
);

/// <summary>Lead criado pela API pública (site) — origem fixada em "Site".</summary>
public record CreateLeadPublicoDto(
    [Required, MaxLength(150)] string Nome,
    [OptionalEmail, MaxLength(200)] string? Email,
    [MaxLength(30)] string? Telefone,
    string? Mensagem,
    [Range(1, int.MaxValue)] int? ImovelId
);

/// <summary>Lead registrado manualmente pela equipe (ex.: contato vindo por WhatsApp ou portal).</summary>
public record CreateLeadManualDto(
    [Required, MaxLength(150)] string Nome,
    [OptionalEmail, MaxLength(200)] string? Email,
    [MaxLength(30)] string? Telefone,
    string? Mensagem,
    [Range(1, int.MaxValue)] int? ImovelId,
    [EnumDataType(typeof(LeadOrigem))] LeadOrigem Origem
);

public record UpdateLeadDto(
    [EnumDataType(typeof(LeadStatus))] LeadStatus Status,
    [Range(1, int.MaxValue)] int? CorretorResponsavelId
);

public record CreateInteracaoDto([Required] string Texto);
