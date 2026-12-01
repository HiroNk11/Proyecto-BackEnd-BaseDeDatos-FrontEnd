namespace ComercioPedidos.Application.Entitites;

public sealed class PagoPedido
{
    public long Id { get; set; }
    public int PedidoId { get; set; }
    public string? PagoId { get; set; }
    public string? PreferenciaId { get; set; }
    public string Proveedor { get; set; } = "MercadoPago";
    public string EstadoPago { get; set; } = "Pendiente";
    public decimal Monto { get; set; }
    public string Moneda { get; set; } = "ARS";
    public string ExternalReference { get; set; } = "";
    public DateTime? FechaAcreditacionUtc { get; set; }
    public string? MetodoPago { get; set; }
    public string? UltimoWebhookId { get; set; }
    public Guid CorrelationId { get; set; } = Guid.NewGuid();
    public bool Simulado { get; set; }
    public bool RequiereRevision { get; set; }
    public string? InitPoint { get; set; }
    public string? SandboxInitPoint { get; set; }
    public DateTime? PreferenceLeaseUntilUtc { get; set; }
    public Guid Version { get; set; }
}
