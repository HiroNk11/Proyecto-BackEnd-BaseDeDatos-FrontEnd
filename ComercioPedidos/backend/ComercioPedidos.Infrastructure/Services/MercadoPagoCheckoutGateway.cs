using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Exceptions;
using ComercioPedidos.Application.Services;
using Microsoft.Extensions.Options;
namespace ComercioPedidos.Infrastructure.Services;

public sealed class MercadoPagoCheckoutGateway(HttpClient http, IOptions<MercadoPagoOptions> options) : IPaymentGateway
{
    public bool Simulated => false;
    private async Task<JsonDocument> Send(HttpMethod method, string route, object? body, CancellationToken ct)
    {
        if (options.Value.Simulated || !options.Value.IsValid(options.Value.ProductionEnvironment)) throw new PasarelaPagoException();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.TimeoutSeconds));
        try
        {
            using var request = new HttpRequestMessage(method, "https://api.mercadopago.com" + route); request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.Value.AccessToken); if (body is not null) request.Content = JsonContent.Create(body);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token); if (!response.IsSuccessStatusCode) throw new PasarelaPagoException();
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token); using var buffer = new MemoryStream(); var chunk = new byte[8192]; int read;
            while ((read = await stream.ReadAsync(chunk, timeout.Token)) > 0) { if (buffer.Length + read > 262144) throw new PasarelaPagoException(); await buffer.WriteAsync(chunk.AsMemory(0, read), timeout.Token); }
            return JsonDocument.Parse(buffer.ToArray());
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException) { throw new PasarelaPagoException(); }
    }
    public async Task<PreferenciaPagoDto> CreatePreferenceAsync(PaymentPreferenceRequest request, CancellationToken ct)
    {
        var config = options.Value;
        using var json = await Send(HttpMethod.Post, "/checkout/preferences", new { external_reference = request.PedidoId.ToString(CultureInfo.InvariantCulture), items = request.Items.Select(i => new { id = i.ProductoId.ToString(CultureInfo.InvariantCulture), title = i.Nombre, quantity = i.Cantidad, currency_id = "ARS", unit_price = i.Precio }), metadata = new { order_payment_key = request.CorrelationId.ToString("N") }, back_urls = new { success = config.SuccessUrl, failure = config.FailureUrl, pending = config.PendingUrl }, notification_url = config.NotificationUrl, auto_return = "approved" }, ct);
        try
        {
            var root = json.RootElement; var id = root.GetProperty("id").GetString()!; var init = root.GetProperty(config.UseSandbox ? "sandbox_init_point" : "init_point").GetString()!; var sandbox = root.GetProperty("sandbox_init_point").GetString();
            if (string.IsNullOrWhiteSpace(id) || id.Length > 200 || !CheckoutUrl(init) || sandbox is not null && !CheckoutUrl(sandbox)) throw new PasarelaPagoException();
            return new(id, init, sandbox, "real");
        }
        catch (Exception e) when (e is KeyNotFoundException or InvalidOperationException) { throw new PasarelaPagoException(); }
    }
    public async Task<VerifiedPayment> GetPaymentAsync(string id, CancellationToken ct)
    {
        if (!long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value <= 0) throw new PasarelaPagoException();
        using var json = await Send(HttpMethod.Get, "/v1/payments/" + value.ToString(CultureInfo.InvariantCulture), null, ct);
        try
        {
            var root = json.RootElement;
            if (root.GetProperty("collector_id").ToString() != options.Value.CollectorId) throw new PasarelaPagoException();
            var approved = root.TryGetProperty("date_approved", out var date) && date.ValueKind == JsonValueKind.String ? date.GetDateTimeOffset().UtcDateTime : (DateTime?)null;
            var key = root.GetProperty("metadata").GetProperty("order_payment_key").GetString();
            return new(root.GetProperty("id").ToString(), root.GetProperty("status").GetString()!, root.GetProperty("transaction_amount").GetDecimal(), root.GetProperty("currency_id").GetString()!, root.GetProperty("external_reference").GetString()!, Guid.Parse(key!), approved, root.GetProperty("payment_method_id").GetString() ?? "", root.GetProperty("live_mode").GetBoolean());
        }
        catch (Exception e) when (e is KeyNotFoundException or InvalidOperationException or FormatException or JsonException) { throw new PasarelaPagoException(); }
    }
    private static bool CheckoutUrl(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.UserInfo.Length == 0 && uri.Host is "www.mercadopago.com.ar" or "sandbox.mercadopago.com.ar" or "www.mercadopago.com" or "sandbox.mercadopago.com";
}
