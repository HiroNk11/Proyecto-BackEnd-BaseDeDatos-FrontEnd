using ComercioPedidos.Application.DTO;
namespace ComercioPedidos.Application.Services;

public interface IPaymentGateway
{
    bool Simulated { get; }
    Task<PreferenciaPagoDto> CreatePreferenceAsync(PaymentPreferenceRequest request, CancellationToken ct);
    Task<VerifiedPayment> GetPaymentAsync(string id, CancellationToken ct);
}
public interface IPagoService
{
    Task<PreferenciaPagoDto> CrearPreferenciaAsync(int pedidoId, CancellationToken ct);
    Task<EstadoPagoDto> EstadoAsync(int pedidoId, CancellationToken ct);
    Task ProcesarWebhookAsync(string dataId, string requestId, string signature, CancellationToken ct);
    Task SimularAsync(int pedidoId, CancellationToken ct);
    Task<ArchivoComprobante> ComprobanteAsync(int pedidoId, CancellationToken ct);
}
