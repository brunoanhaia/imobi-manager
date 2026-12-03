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
public record CreateLeadPublicoDto(string Nome, string? Email, string? Telefone, string? Mensagem, int? ImovelId);

/// <summary>Lead registrado manualmente pela equipe (ex.: contato vindo por WhatsApp ou portal).</summary>
public record CreateLeadManualDto(string Nome, string? Email, string? Telefone, string? Mensagem, int? ImovelId, LeadOrigem Origem);

public record UpdateLeadDto(LeadStatus Status, int? CorretorResponsavelId);

public record CreateInteracaoDto(string Texto);
