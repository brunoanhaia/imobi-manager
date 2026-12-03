namespace ImobiManager.Api.Domain;

public enum VistoriaTipo
{
    Entrada = 1,
    Saida = 2
}

public enum VistoriaStatus
{
    Agendada = 1,
    Realizada = 2
}

/// <summary>B5 — Laudo de vistoria de entrada/saída vinculado ao contrato.</summary>
public class Vistoria
{
    public int Id { get; set; }
    public int ContratoId { get; set; }
    public Contrato? Contrato { get; set; }

    public VistoriaTipo Tipo { get; set; }
    public VistoriaStatus Status { get; set; } = VistoriaStatus.Agendada;

    /// <summary>Data agendada/realizada da vistoria.</summary>
    public DateOnly Data { get; set; }
    /// <summary>Observações gerais do laudo.</summary>
    public string? ObservacoesGerais { get; set; }
    /// <summary>Complemento do locatário no ato da vistoria (nome, documento).</summary>
    public string? AcompanhanteLocatario { get; set; }

    public int RegistradoPorId { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime? RealizadaEm { get; set; }

    public List<VistoriaItem> Itens { get; set; } = new();
    public List<VistoriaFoto> Fotos { get; set; } = new();
}

/// <summary>Estado/observações por ambiente (ex.: "Sala — pintura nova, piso laminado OK").</summary>
public class VistoriaItem
{
    public int Id { get; set; }
    public int VistoriaId { get; set; }
    public Vistoria? Vistoria { get; set; }
    public string Comodo { get; set; } = string.Empty;
    public string Descricao { get; set; } = string.Empty;
}

public class VistoriaFoto
{
    public int Id { get; set; }
    public int VistoriaId { get; set; }
    public Vistoria? Vistoria { get; set; }
    public string StorageKey { get; set; } = string.Empty;
    public string NomeArquivo { get; set; } = string.Empty;
    public int Ordem { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}
