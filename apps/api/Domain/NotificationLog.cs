namespace ImobiManager.Api.Domain;

public enum NotificationType
{
    Vencimento = 1,
    Atraso = 2
}

/// <summary>Idempotency record for a delivered billing notification.</summary>
public class NotificationLog
{
    public int Id { get; set; }
    public int MensalidadeId { get; set; }
    public NotificationType Type { get; set; }
    public DateOnly Date { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
