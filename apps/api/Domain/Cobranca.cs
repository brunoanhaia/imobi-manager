namespace ImobiManager.Api.Domain;

public enum CobrancaVia
{
    Boleto = 1,
    Pix = 2
}

public enum CobrancaStatus
{
    Emitida = 1,
    Paga = 2,
    Cancelada = 3
}

/// <summary>
/// B2 — Cobrança emitida para uma mensalidade (boleto ou PIX).
/// Com o gateway inativo a emissão é SIMULADA (registrada e marcada como tal).
/// </summary>
public class Cobranca
{
    public int Id { get; set; }
    public int MensalidadeId { get; set; }
    public Mensalidade? Mensalidade { get; set; }

    public CobrancaVia Via { get; set; }
    public CobrancaStatus Status { get; set; } = CobrancaStatus.Emitida;

    public DateOnly Vencimento { get; set; }
    public decimal Valor { get; set; }

    /// <summary>Linha digitável (47 posições) quando boleto.</summary>
    public string? LinhaDigitavel { get; set; }
    /// <summary>PIX copia-e-cola quando PIX.</summary>
    public string? PixCopiaECola { get; set; }

    /// <summary>Provedor usado na emissão (ex.: "Simulado").</summary>
    public string Provedor { get; set; } = "Simulado";
    /// <summary>Emissão simulada (gateway inativo) — não é pagável de verdade.</summary>
    public bool Simulada { get; set; }
    public string? Observacao { get; set; }

    public int EmitidaPorId { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime? PagaEm { get; set; }
}
