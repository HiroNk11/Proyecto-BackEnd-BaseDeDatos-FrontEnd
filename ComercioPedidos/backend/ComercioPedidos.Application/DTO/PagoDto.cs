namespace ComercioPedidos.Application.DTO;

public sealed record PreferenciaPagoDto(string PreferenceId, string InitPoint, string? SandboxInitPoint, string Mode);
public sealed record EstadoPagoDto(string EstadoPago, string Mode, string? PagoId, decimal Monto, string Moneda, DateTime? FechaAcreditacionUtc, string? MetodoPago, bool RequiereRevision);
public sealed record PaymentItem(int ProductoId, string Nombre, int Cantidad, decimal Precio);
public sealed record PaymentPreferenceRequest(int PedidoId, Guid CorrelationId, IReadOnlyList<PaymentItem> Items);
public sealed record VerifiedPayment(string Id, string Status, decimal Amount, string Currency, string ExternalReference, Guid CorrelationId, DateTime? ApprovedAtUtc, string Method, bool LiveMode);
public sealed record ArchivoComprobante(byte[] Contenido, string Nombre);
