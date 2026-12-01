namespace ComercioPedidos.Application.Entitites;

public sealed class WebhookPagoLog
{
    public long Id { get; set; }
    public string NotificationKey { get; set; } = "";
    public string PaymentId { get; set; } = "";
    public string Status { get; set; } = "";
    public int? PedidoId { get; set; }
    public string RequestId { get; set; } = "";
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
    public bool Verificado { get; set; }
    public bool Simulado { get; set; }
    public string Resultado { get; set; } = "";
    public decimal? Monto { get; set; }
}
