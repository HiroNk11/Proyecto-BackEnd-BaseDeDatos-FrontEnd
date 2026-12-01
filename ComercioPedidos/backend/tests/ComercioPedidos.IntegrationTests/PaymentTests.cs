using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Enums;
using ComercioPedidos.Application.Services;
using ComercioPedidos.Application.Rules;
using ComercioPedidos.Infrastructure.Data;
using ComercioPedidos.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PdfSharp.Pdf.IO;
namespace ComercioPedidos.IntegrationTests;

public sealed class PaymentTests
{
    private const string Secret = "test-fixture-webhook-secret";
    private static ApiFactory Factory(FakeGateway gateway, bool sandbox = false) => new(services => { services.RemoveAll<IPaymentGateway>(); services.AddSingleton<IPaymentGateway>(gateway); services.PostConfigure<MercadoPagoOptions>(o => { o.WebhookSecret = Secret; o.UseSandbox = sandbox; }); });
    private static async Task<(int Product, int Client, int Order)> Seed(HttpClient client, int stock = 3, int quantity = 2)
    {
        var product = await client.PostAsJsonAsync("/api/productos", new { nombre = "Remera algodón negra L", precio = 100, stock, stockMinimo = 1, activo = true }); product.EnsureSuccessStatusCode(); var productId = (await product.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var customer = await client.PostAsJsonAsync("/api/clientes", new { nombre = "Lucía", apellido = "Demo", email = "lucia@example.com", activo = true }); customer.EnsureSuccessStatusCode(); var clientId = (await customer.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var order = await client.PostAsJsonAsync("/api/pedidos", new { clienteId = clientId, detalles = new[] { new { productoId = productId, cantidad = quantity } } }); order.EnsureSuccessStatusCode(); return (productId, clientId, await order.Content.ReadFromJsonAsync<int>());
    }
    private static async Task<HttpResponseMessage> Webhook(HttpClient client, string id = "payment-1", bool valid = true)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/webhooks/mercadopago?data.id={id}") { Content = JsonContent.Create(new { status = "approved", data = new { id = "untrusted-body-id" } }) };
        request.Headers.Add("x-request-id", "request-123"); request.Headers.Add("x-signature", "ts=1700000000000,v1=" + MercadoPagoSignature.Sign(id, "request-123", "1700000000000", valid ? Secret : "wrong-secret")); return await client.SendAsync(request);
    }
    [Fact]
    public async Task PreferenceUsesHistoricPricesAndAlreadyReservedLastUnitWithoutDoubleDeduction()
    {
        var gateway = new FakeGateway(); using var factory = Factory(gateway); using var client = factory.Client(); var data = await Seed(client, 1, 1);
        var response = await client.PostAsync($"/api/pedidos/{data.Order}/preferencia-pago", null); Assert.Equal(200, (int)response.StatusCode); var preference = await response.Content.ReadFromJsonAsync<PreferenciaPagoDto>(); Assert.Equal("simulated", preference!.Mode); Assert.Equal(100, Assert.Single(gateway.Request!.Items).Precio);
        Assert.Equal(200, (int)(await client.PostAsync($"/api/pedidos/{data.Order}/preferencia-pago", null)).StatusCode); Assert.Equal(1, gateway.Creates);
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); Assert.Equal(0, (await db.Productos.FindAsync(data.Product))!.Stock); Assert.Equal(2, await db.MovimientosStock.CountAsync()); Assert.Single(await db.PagosPedidos.ToListAsync());
    }
    [Fact]
    public async Task PreferencePdfAndStatusRequireOwnershipAndPendingOrder()
    {
        using var factory = new ApiFactory(); using var admin = factory.Client(); var data = await Seed(admin); using var other = factory.Client("Cliente", "999"); using var own = factory.Client("Cliente", data.Client.ToString()); using var anonymous = factory.Client(null);
        foreach (var suffix in new[] { "pago", "comprobante" }) { Assert.Equal(403, (int)(await other.GetAsync($"/api/pedidos/{data.Order}/{suffix}")).StatusCode); Assert.Equal(401, (int)(await anonymous.GetAsync($"/api/pedidos/{data.Order}/{suffix}")).StatusCode); Assert.Equal(200, (int)(await own.GetAsync($"/api/pedidos/{data.Order}/{suffix}")).StatusCode); }
        Assert.Equal(403, (int)(await other.PostAsync($"/api/pedidos/{data.Order}/preferencia-pago", null)).StatusCode); Assert.Equal(403, (int)(await other.PostAsync($"/api/pedidos/{data.Order}/simular-pago", null)).StatusCode); Assert.Equal(200, (int)(await own.PostAsync($"/api/pedidos/{data.Order}/preferencia-pago", null)).StatusCode);
        await admin.PutAsync($"/api/pedidos/{data.Order}/confirmar", null); Assert.Equal(409, (int)(await admin.PostAsync($"/api/pedidos/{data.Order}/preferencia-pago", null)).StatusCode);
    }
    [Fact]
    public async Task ValidSignedReverseFetchConfirmsOnceWithAtomicAuditOutboxAndNoStockChange()
    {
        var gateway = new FakeGateway(); using var factory = Factory(gateway); using var client = factory.Client(); var data = await Seed(client); (await client.PostAsync($"/api/pedidos/{data.Order}/preferencia-pago", null)).EnsureSuccessStatusCode(); using var anonymous = factory.Client(null);
        Assert.Equal(200, (int)(await Webhook(anonymous)).StatusCode); Assert.Equal(200, (int)(await Webhook(anonymous)).StatusCode); Assert.Equal(2, gateway.Fetches);
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); var payment = await db.PagosPedidos.SingleAsync(); Assert.Equal("Aprobado", payment.EstadoPago); Assert.Equal("payment-1", payment.PagoId); Assert.Equal(EstadoPedido.Confirmado, (await db.Pedidos.FindAsync(data.Order))!.Estado); Assert.Equal(2, await db.HistorialEstadosPedidos.CountAsync()); Assert.Equal(2, await db.OutboxEvents.CountAsync()); Assert.Single(await db.WebhookPagoLogs.ToListAsync()); Assert.Equal(1, (await db.Productos.FindAsync(data.Product))!.Stock); Assert.Equal(2, await db.MovimientosStock.CountAsync());
    }
    [Fact]
    public async Task InvalidSignatureIsAuditedBeforeAnyReverseFetch()
    {
        var gateway = new FakeGateway(); using var factory = Factory(gateway); using var client = factory.Client(); var data = await Seed(client); await client.PostAsync($"/api/pedidos/{data.Order}/preferencia-pago", null);
        using var response = await Webhook(client, valid: false); Assert.Equal(401, (int)response.StatusCode); Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType); Assert.Equal(0, gateway.Fetches);
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); Assert.False((await db.WebhookPagoLogs.SingleAsync()).Verificado); Assert.Equal(EstadoPedido.Pendiente, (await db.Pedidos.FindAsync(data.Order))!.Estado);
    }
    [Theory]
    [InlineData("rejected", "Rechazado")]
    [InlineData("cancelled", "Cancelado")]
    [InlineData("pending", "Pendiente")]
    public async Task BrowserBodyCannotOverrideProviderStatus(string providerStatus, string expected)
    {
        var gateway = new FakeGateway { Status = providerStatus }; using var factory = Factory(gateway); using var client = factory.Client(); var data = await Seed(client); await client.PostAsync($"/api/pedidos/{data.Order}/preferencia-pago", null); Assert.Equal(200, (int)(await Webhook(client)).StatusCode);
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); Assert.Equal(expected, (await db.PagosPedidos.SingleAsync()).EstadoPago); Assert.Equal(EstadoPedido.Pendiente, (await db.Pedidos.FindAsync(data.Order))!.Estado); Assert.Equal(1, await db.HistorialEstadosPedidos.CountAsync());
    }
    [Theory]
    [InlineData("amount")]
    [InlineData("currency")]
    [InlineData("reference")]
    [InlineData("correlation")]
    [InlineData("id")]
    public async Task VerifiedPaymentMustMatchOrderAndIntegration(string mismatch)
    {
        var gateway = new FakeGateway { Mismatch = mismatch }; using var factory = Factory(gateway); using var client = factory.Client(); var data = await Seed(client); await client.PostAsync($"/api/pedidos/{data.Order}/preferencia-pago", null); Assert.Equal(409, (int)(await Webhook(client)).StatusCode);
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); Assert.Equal(EstadoPedido.Pendiente, (await db.Pedidos.FindAsync(data.Order))!.Estado); Assert.False((await db.WebhookPagoLogs.SingleAsync()).Verificado); Assert.Equal("Pendiente", (await db.PagosPedidos.SingleAsync()).EstadoPago);
    }
    [Fact]
    public async Task SimulatedCheckoutStillVerifiesHmacAndReverseFetchAndProducesValidPdf()
    {
        using var factory = new ApiFactory(); using var client = factory.Client(); var data = await Seed(client); var pending = await client.GetAsync($"/api/pedidos/{data.Order}/comprobante"); Assert.Equal("application/pdf", pending.Content.Headers.ContentType!.MediaType); Assert.True(pending.Headers.CacheControl!.NoStore); Assert.Equal("%PDF-", Encoding.ASCII.GetString((await pending.Content.ReadAsByteArrayAsync())[..5]));
        Assert.Equal(200, (int)(await client.PostAsync($"/api/pedidos/{data.Order}/simular-pago", null)).StatusCode); Assert.Equal(200, (int)(await client.PostAsync($"/api/pedidos/{data.Order}/simular-pago", null)).StatusCode); var status = await client.GetFromJsonAsync<EstadoPagoDto>($"/api/pedidos/{data.Order}/pago"); Assert.Equal("Aprobado", status!.EstadoPago); Assert.Equal("simulated", status.Mode);
        var file = await client.GetByteArrayAsync($"/api/pedidos/{data.Order}/comprobante"); using var document = PdfReader.Open(new MemoryStream(file), PdfDocumentOpenMode.Import); Assert.True(document.PageCount >= 1);
        if (Environment.GetEnvironmentVariable("COMERCIO_PDF_QA_DIR") is string directory) { Directory.CreateDirectory(directory); await File.WriteAllBytesAsync(Path.Combine(directory, "comprobante-pendiente.pdf"), await pending.Content.ReadAsByteArrayAsync()); await File.WriteAllBytesAsync(Path.Combine(directory, "comprobante-acreditado.pdf"), file); }
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); Assert.Single(await db.WebhookPagoLogs.ToListAsync()); Assert.Equal(2, await db.HistorialEstadosPedidos.CountAsync());
    }
    [SqlServerFact]
    public async Task ConcurrentDuplicateNotificationsReturn200AndCommitOneConfirmation()
    {
        var gateway = new FakeGateway(); using var factory = Factory(gateway); using var client = factory.Client(); var data = await Seed(client); await client.PostAsync($"/api/pedidos/{data.Order}/preferencia-pago", null); var responses = await Task.WhenAll(Webhook(client), Webhook(client)); Assert.All(responses, r => Assert.Equal(200, (int)r.StatusCode)); using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); Assert.Single(await db.WebhookPagoLogs.ToListAsync()); Assert.Equal(2, await db.HistorialEstadosPedidos.CountAsync()); Assert.Equal(2, await db.OutboxEvents.CountAsync());
    }
    [Fact]
    public async Task PaidCancelledOrderIsFlaggedWithoutResurrectionOrSecondReservation()
    {
        var gateway = new FakeGateway(); using var factory = Factory(gateway); using var client = factory.Client(); var data = await Seed(client); await client.PostAsync($"/api/pedidos/{data.Order}/preferencia-pago", null); await client.PutAsync($"/api/pedidos/{data.Order}/cancelar", null); Assert.Equal(200, (int)(await Webhook(client)).StatusCode); using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); Assert.Equal(EstadoPedido.Cancelado, (await db.Pedidos.FindAsync(data.Order))!.Estado); Assert.True((await db.PagosPedidos.SingleAsync()).RequiereRevision); Assert.Equal(3, (await db.Productos.FindAsync(data.Product))!.Stock);
    }
    [Fact]
    public async Task RefundAndSecondApprovedPaymentAreAuditedWithoutConfirmingAgain()
    {
        var gateway = new FakeGateway(); using var factory = Factory(gateway); using var client = factory.Client(); var data = await Seed(client); await client.PostAsync($"/api/pedidos/{data.Order}/preferencia-pago", null); await Webhook(client); await Webhook(client, "payment-2"); gateway.Status = "refunded"; await Webhook(client); gateway.Status = "pending"; await Webhook(client);
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); var payment = await db.PagosPedidos.SingleAsync(); Assert.Equal("Reembolsado", payment.EstadoPago); Assert.Equal("payment-1", payment.PagoId); Assert.True(payment.RequiereRevision); Assert.Equal(2, await db.HistorialEstadosPedidos.CountAsync()); Assert.Equal(4, await db.WebhookPagoLogs.CountAsync());
    }
    [Theory]
    [InlineData(false, false, 409)]
    [InlineData(false, true, 200)]
    [InlineData(true, false, 200)]
    [InlineData(true, true, 409)]
    public async Task RealGatewayRequiresMatchingLiveOrSandboxEnvironment(bool live, bool sandbox, int expected)
    {
        var gateway = new FakeGateway { IsSimulated = false, Live = live }; using var factory = Factory(gateway, sandbox); using var client = factory.Client(); var data = await Seed(client); await client.PostAsync($"/api/pedidos/{data.Order}/preferencia-pago", null); Assert.Equal(expected, (int)(await Webhook(client)).StatusCode);
    }
    [Fact]
    public async Task SimulationIsNotAvailableWhenGatewayIsReal()
    {
        var gateway = new FakeGateway { IsSimulated = false }; using var factory = Factory(gateway); using var client = factory.Client(); var data = await Seed(client); Assert.Equal(404, (int)(await client.PostAsync($"/api/pedidos/{data.Order}/simular-pago", null)).StatusCode); Assert.Equal(0, gateway.Creates);
    }
    [Fact]
    public async Task ProviderUnavailableDoesNotConfirmOrConsumeNotificationAndCanRetry()
    {
        var gateway = new FakeGateway { Unavailable = true }; using var factory = Factory(gateway); using var client = factory.Client(); var data = await Seed(client); await client.PostAsync($"/api/pedidos/{data.Order}/preferencia-pago", null); Assert.Equal(502, (int)(await Webhook(client)).StatusCode);
        using (var scope = factory.Services.CreateScope()) { var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); Assert.Empty(await db.WebhookPagoLogs.ToListAsync()); Assert.Equal(EstadoPedido.Pendiente, (await db.Pedidos.FindAsync(data.Order))!.Estado); }
        gateway.Unavailable = false; Assert.Equal(200, (int)(await Webhook(client)).StatusCode);
    }
    [SqlServerFact]
    public async Task ConcurrentPreferenceCreationHasOneProviderCall()
    {
        var gateway = new FakeGateway { Delay = 300 }; using var factory = Factory(gateway); using var client = factory.Client(); var data = await Seed(client); var replies = await Task.WhenAll(client.PostAsync($"/api/pedidos/{data.Order}/preferencia-pago", null), client.PostAsync($"/api/pedidos/{data.Order}/preferencia-pago", null)); Assert.Contains(replies, r => (int)r.StatusCode == 200); Assert.All(replies, r => Assert.Contains((int)r.StatusCode, new[] { 200, 409 })); Assert.Equal(1, gateway.Creates);
    }
    [Fact]
    public async Task AcceptedWebhookAuditIsAppendOnly()
    {
        var gateway = new FakeGateway(); using var factory = Factory(gateway); using var client = factory.Client(); var data = await Seed(client); await client.PostAsync($"/api/pedidos/{data.Order}/preferencia-pago", null); await Webhook(client); using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); (await db.WebhookPagoLogs.SingleAsync()).Resultado = "rewritten"; await Assert.ThrowsAsync<ComercioPedidos.Application.Exceptions.ReglaNegocioException>(() => db.SaveChangesAsync());
    }
    [Fact]
    public async Task CancellationAfterApprovalFlagsReviewWithoutClaimingAutomaticRefund()
    {
        using var factory = new ApiFactory(); using var client = factory.Client(); var data = await Seed(client); await client.PostAsync($"/api/pedidos/{data.Order}/simular-pago", null); Assert.Equal(204, (int)(await client.PutAsync($"/api/pedidos/{data.Order}/cancelar", null)).StatusCode); var status = await client.GetFromJsonAsync<EstadoPagoDto>($"/api/pedidos/{data.Order}/pago"); Assert.Equal("Aprobado", status!.EstadoPago); Assert.True(status.RequiereRevision);
    }
    private sealed class FakeGateway : IPaymentGateway
    {
        public bool IsSimulated = true; public bool Live; public bool Unavailable; public int Delay; public bool Simulated => IsSimulated; public int Creates; public int Fetches; public string Status = "approved"; public string? Mismatch; public PaymentPreferenceRequest? Request;
        public async Task<PreferenciaPagoDto> CreatePreferenceAsync(PaymentPreferenceRequest request, CancellationToken ct) { Interlocked.Increment(ref Creates); Request = request; if (Delay > 0) await Task.Delay(Delay, ct); return new("fixture-preference", "/pedidos?checkout=simulado", null, Simulated ? "simulated" : "real"); }
        public Task<VerifiedPayment> GetPaymentAsync(string id, CancellationToken ct) { Interlocked.Increment(ref Fetches); if (Unavailable) throw new ComercioPedidos.Application.Exceptions.PasarelaPagoException(); var req = Request!; return Task.FromResult(new VerifiedPayment(Mismatch == "id" ? "different" : id, Status, req.Items.Sum(i => i.Precio * i.Cantidad) + (Mismatch == "amount" ? 1 : 0), Mismatch == "currency" ? "USD" : "ARS", Mismatch == "reference" ? "999999" : req.PedidoId.ToString(), Mismatch == "correlation" ? Guid.NewGuid() : req.CorrelationId, new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc), "visa", Live)); }
    }
}
