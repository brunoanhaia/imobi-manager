namespace ImobiManager.Api.Domain;

public enum NotificacaoTipo
{
    Vencimento = 1,
    Atraso = 2
}

/// <summary>
/// B4 — send record kept for idempotency: one notification per
/// (mensalidade, tipo, dia), even with Hangfire retries or a repeated manual dispatch.
/// </summary>
public class NotificacaoEnviada
{
    public int Id { get; set; }
    public int MensalidadeId { get; set; }
    public Mensalidade? Mensalidade { get; set; }

    public NotificacaoTipo Tipo { get; set; }
    public DateOnly Data { get; set; }
    public DateTime EnviadoEm { get; set; } = DateTime.UtcNow;
}
