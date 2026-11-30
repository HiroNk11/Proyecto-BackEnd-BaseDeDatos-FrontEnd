namespace ComercioPedidos.Application.Entitites;

public sealed class OutboxEvent
{
    public Guid EventId { get; set; } = Guid.NewGuid();
    public string EventType { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = string.Empty;
    public string EstadoEnvio { get; set; } = "Pendiente";
    public int Intentos { get; set; }
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
    public DateTime ProximoIntentoUtc { get; set; } = DateTime.UtcNow;
    public Guid? LeaseId { get; set; }
    public DateTime? LeaseUntilUtc { get; set; }
    public DateTime? SentAtUtc { get; set; }
}
