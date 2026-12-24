using System.ComponentModel.DataAnnotations;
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
    [param: Required, MaxLength(150)] string Nome,
    [param: EmailAddress, MaxLength(200)] string? Email,
    [param: MaxLength(30)] string? Telefone,
    [param: MaxLength(4000)] string? Mensagem,
    int? ImovelId);

/// <summary>Lead registrado manualmente pela equipe (ex.: contato vindo por WhatsApp ou portal).</summary>
public record CreateLeadManualDto(
    [param: Required, MaxLength(150)] string Nome,
    [param: EmailAddress, MaxLength(200)] string? Email,
    [param: MaxLength(30)] string? Telefone,
    [param: MaxLength(4000)] string? Mensagem,
    int? ImovelId,
    [param: EnumDataType(typeof(LeadOrigem))] LeadOrigem Origem);

public record UpdateLeadDto(
    [param: EnumDataType(typeof(LeadStatus))] LeadStatus Status,
    [param: Range(1, int.MaxValue)] int? CorretorResponsavelId);

public record CreateInteracaoDto(
    [param: Required, MaxLength(4000)] string Texto);
