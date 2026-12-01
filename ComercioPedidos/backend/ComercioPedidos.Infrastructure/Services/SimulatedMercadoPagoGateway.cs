using System.Collections.Concurrent;
using System.Globalization;
using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Entitites;
using ComercioPedidos.Application.Exceptions;
using ComercioPedidos.Application.Services;
namespace ComercioPedidos.Infrastructure.Services;

public sealed class SimulatedMercadoPagoGateway : IPaymentGateway
{
    private readonly ConcurrentDictionary<string, VerifiedPayment> payments = new();
    public bool Simulated => true;
    public Task<PreferenciaPagoDto> CreatePreferenceAsync(PaymentPreferenceRequest request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested(); var url = $"/pedidos?checkout=simulado&pedidoId={request.PedidoId}";
        return Task.FromResult(new PreferenciaPagoDto("sim-pref-" + request.CorrelationId.ToString("N"), url, url, "simulated"));
    }
    public VerifiedPayment Approve(PagoPedido pago)
    {
        var id = "sim-" + pago.CorrelationId.ToString("N");
        return payments.GetOrAdd(id, _ => new(id, "approved", pago.Monto, pago.Moneda, pago.PedidoId.ToString(CultureInfo.InvariantCulture), pago.CorrelationId, DateTime.UtcNow, "simulado", false));
    }
    public Task<VerifiedPayment> GetPaymentAsync(string id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested(); return Task.FromResult(payments.TryGetValue(id, out var payment) ? payment : throw new PasarelaPagoException());
    }
}
