using System.Net;
using System.Text.Json;
using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Exceptions;
using ComercioPedidos.Infrastructure.Services;
using Microsoft.Extensions.Options;
namespace ComercioPedidos.IntegrationTests;

public sealed class MercadoPagoGatewayTests
{
    private static MercadoPagoOptions Config() => new() { EnableExternalProvider = true, AccessToken = "TEST-fixture-not-a-real-token", WebhookSecret = "fixture-not-real-secret", CollectorId = "123", UseSandbox = true, NotificationUrl = "https://api.example.com/api/webhooks/mercadopago", SuccessUrl = "https://shop.example.com/pedidos", FailureUrl = "https://shop.example.com/pedidos", PendingUrl = "https://shop.example.com/pedidos" };
    [Fact]
    public async Task CheckoutPreferenceSendsOnlyActualItemsAndServerCorrelation()
    {
        var correlation = Guid.NewGuid(); using var http = new HttpClient(new Stub(async request =>
        {
            Assert.Equal("https://api.mercadopago.com/checkout/preferences", request.RequestUri!.ToString()); Assert.Equal(HttpMethod.Post, request.Method); Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            using var document = JsonDocument.Parse(await request.Content!.ReadAsStringAsync()); var root = document.RootElement; Assert.Equal("42", root.GetProperty("external_reference").GetString()); Assert.Equal(correlation.ToString("N"), root.GetProperty("metadata").GetProperty("order_payment_key").GetString()); Assert.Equal(18500, root.GetProperty("items")[0].GetProperty("unit_price").GetDecimal()); Assert.Equal("ARS", root.GetProperty("items")[0].GetProperty("currency_id").GetString()); Assert.Equal(2, root.GetProperty("items")[0].GetProperty("quantity").GetInt32()); Assert.Equal(Config().NotificationUrl, root.GetProperty("notification_url").GetString());
            return Json(new { id = "preference-42", init_point = "https://www.mercadopago.com.ar/checkout/v1/redirect?pref_id=42", sandbox_init_point = "https://sandbox.mercadopago.com.ar/checkout/v1/redirect?pref_id=42" });
        })); var gateway = new MercadoPagoCheckoutGateway(http, Options.Create(Config())); var result = await gateway.CreatePreferenceAsync(new(42, correlation, [new(1, "Remera", 2, 18500)]), default); Assert.Equal("real", result.Mode); Assert.Contains("sandbox.mercadopago.com.ar", result.InitPoint);
    }
    [Theory]
    [InlineData("123", true)]
    [InlineData("456", false)]
    public async Task ReverseFetchValidatesCollectorAndReadsProviderPayment(string collector, bool valid)
    {
        var key = Guid.NewGuid(); using var http = new HttpClient(new Stub(request => { Assert.Equal("https://api.mercadopago.com/v1/payments/12345", request.RequestUri!.ToString()); return Task.FromResult(Json(new { id = 12345, collector_id = long.Parse(collector), status = "approved", transaction_amount = 37000, currency_id = "ARS", external_reference = "42", metadata = new { order_payment_key = key.ToString("N") }, date_approved = "2026-11-30T12:00:00Z", payment_method_id = "visa", live_mode = false })); })); var gateway = new MercadoPagoCheckoutGateway(http, Options.Create(Config())); if (valid) { var payment = await gateway.GetPaymentAsync("12345", default); Assert.Equal(37000, payment.Amount); Assert.Equal(key, payment.CorrelationId); Assert.False(payment.LiveMode); } else await Assert.ThrowsAsync<PasarelaPagoException>(() => gateway.GetPaymentAsync("12345", default));
    }
    [Fact]
    public async Task ProviderFailureReturnsSanitizedGatewayException()
    {
        using var http = new HttpClient(new Stub(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("sensitive provider diagnostics") }))); var gateway = new MercadoPagoCheckoutGateway(http, Options.Create(Config())); var error = await Assert.ThrowsAsync<PasarelaPagoException>(() => gateway.GetPaymentAsync("12345", default)); Assert.DoesNotContain("sensitive", error.Message);
    }
    [Fact]
    public void RealModeNeedsSecretCollectorAndHttpsUrls()
    {
        var options = Config(); Assert.True(options.IsValid()); options.WebhookSecret = ""; Assert.False(options.IsValid()); options = Config(); options.NotificationUrl = "http://example.com"; Assert.False(options.IsValid()); Assert.True(new MercadoPagoOptions().IsValid());
    }
    private static HttpResponseMessage Json(object body) => new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(body), System.Text.Encoding.UTF8, "application/json") };
    private sealed class Stub(Func<HttpRequestMessage, Task<HttpResponseMessage>> action) : HttpMessageHandler { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => action(request); }
}
