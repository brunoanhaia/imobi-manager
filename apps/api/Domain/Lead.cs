namespace ImobiManager.Api.Domain;

/// <summary>Origem do lead — rastreável até o canal que o gerou (RF-LEAD-01).</summary>
public enum LeadOrigem
{
    Site = 1,
    Zap = 2,
    VivaReal = 3,
    Olx = 4,
    Manual = 5
}

/// <summary>Pipeline de atendimento do lead.</summary>
public enum LeadStatus
{
    Novo = 1,
    EmAtendimento = 2,
    VisitaAgendada = 3,
    Convertido = 4,
    Perdido = 5
}

/// <summary>Contato interessado originado do site, portais ou cadastro manual (RF-LEAD-01).</summary>
public class Lead
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Telefone { get; set; }
    public string? Mensagem { get; set; }

    public LeadOrigem Origem { get; set; } = LeadOrigem.Manual;
    public int? ImovelId { get; set; }
    public Imovel? Imovel { get; set; }

    /// <summary>Corretor responsável pelo atendimento (usuario).</summary>
    public int? CorretorResponsavelId { get; set; }
    public LeadStatus Status { get; set; } = LeadStatus.Novo;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public List<LeadInteracao> Interacoes { get; set; } = new();
}

/// <summary>Histórico de atendimento do lead.</summary>
public class LeadInteracao
{
    public int Id { get; set; }
    public int LeadId { get; set; }
    public Lead? Lead { get; set; }
    public int? UsuarioId { get; set; }
    public string UsuarioNome { get; set; } = string.Empty;
    public DateTime Data { get; set; } = DateTime.UtcNow;
    public string Texto { get; set; } = string.Empty;
}
