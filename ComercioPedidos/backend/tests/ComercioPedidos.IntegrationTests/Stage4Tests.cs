using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ComercioPedidos.Application.DTO;
using ComercioPedidos.Infrastructure.Data;
using ComercioPedidos.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ComercioPedidos.IntegrationTests;

public sealed class Stage4Tests
{
    private static async Task<(int Product, int Customer)> Seed(HttpClient client)
    {
        var product = await client.PostAsJsonAsync("/api/productos", new { nombre = "Remera negra L", precio = 12000, stock = 5, stockMinimo = 3, activo = true }); product.EnsureSuccessStatusCode();
        var customer = await client.PostAsJsonAsync("/api/clientes", new { nombre = "Cliente", apellido = "Demo", email = "demo@example.com", activo = true }); customer.EnsureSuccessStatusCode();
        return ((await product.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32(), (await customer.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32());
    }
    private static async Task<HttpResponseMessage> Create(HttpClient client, int product, int customer, string key, int quantity = 2)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/pedidos") { Content = JsonContent.Create(new { clienteId = customer, detalles = new[] { new { productoId = product, cantidad = quantity } } }) }; request.Headers.Add("Idempotency-Key", key); return await client.SendAsync(request);
    }
    [Fact]
    public async Task DraftReadsRealCatalogWithoutMutatingOrdersStockOrAudit()
    {
        using var factory = new ApiFactory(); using var client = factory.Client(); var (product, customer) = await Seed(client);
        var response = await client.PostAsJsonAsync("/api/pedidos/borrador-ia", new { texto = "Necesito 6 remeras negras L, 2 telescopios", clienteId = customer }); response.EnsureSuccessStatusCode(); var draft = await response.Content.ReadFromJsonAsync<OrderDraftDto>();
        Assert.Equal("fallback", draft!.ParserUtilizado); Assert.Single(draft.ItemsConAdvertencia); Assert.Single(draft.ItemsNoReconocidos);
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); Assert.Equal(5, (await db.Productos.FindAsync(product))!.Stock); Assert.Empty(await db.Pedidos.ToListAsync()); Assert.Single(await db.MovimientosStock.ToListAsync()); Assert.Empty(await db.OutboxEvents.ToListAsync());
    }
    [Fact]
    public async Task IdenticalRetryReturnsOriginalOrderAndChangedPayloadConflicts()
    {
        using var factory = new ApiFactory(); using var client = factory.Client(); var (product, customer) = await Seed(client);
        using var first = await Create(client, product, customer, "checkout-1"); using var second = await Create(client, product, customer, "checkout-1"); Assert.Equal(201, (int)first.StatusCode); Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        using var conflict = await Create(client, product, customer, "checkout-1", 1); Assert.Equal(409, (int)conflict.StatusCode); Assert.Equal("application/problem+json", conflict.Content.Headers.ContentType!.MediaType);
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); Assert.Single(await db.Pedidos.ToListAsync()); Assert.Single(await db.IdempotencyRecords.ToListAsync()); Assert.Equal(3, (await db.Productos.FindAsync(product))!.Stock); Assert.Equal("StockBajoDetectado", Assert.Single(await db.OutboxEvents.ToListAsync()).EventType);
    }
    [Fact]
    public async Task KeysAreScopedPerAuthenticatedUser()
    {
        using var factory = new ApiFactory(); using var client = factory.Client(); var (product, customer) = await Seed(client);
        (await Create(client, product, customer, "shared-key", 1)).EnsureSuccessStatusCode(); client.DefaultRequestHeaders.Add("X-Test-User", "second-user"); (await Create(client, product, customer, "shared-key", 1)).EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); Assert.Equal(2, await db.Pedidos.CountAsync()); Assert.Equal(2, await db.IdempotencyRecords.CountAsync());
    }
    [Fact]
    public async Task FailedCreationDoesNotConsumeIdempotencyKeyOrEmitEvents()
    {
        using var factory = new ApiFactory(); using var client = factory.Client(); var (product, customer) = await Seed(client);
        Assert.Equal(409, (int)(await Create(client, product, customer, "retry", 6)).StatusCode); Assert.Equal(201, (int)(await Create(client, product, customer, "retry", 1)).StatusCode);
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); Assert.Single(await db.IdempotencyRecords.ToListAsync()); Assert.Empty(await db.OutboxEvents.ToListAsync());
    }
    [Fact]
    public async Task ConfirmationEmitsEventOnlyOnceAndReceiverFailureDoesNotRollbackOrder()
    {
        using var factory = new ApiFactory(); using var client = factory.Client(); var (product, customer) = await Seed(client); var creation = await Create(client, product, customer, "events"); var order = await creation.Content.ReadFromJsonAsync<int>();
        Assert.Equal(204, (int)(await client.PutAsync($"/api/pedidos/{order}/confirmar", null)).StatusCode); Assert.Equal(422, (int)(await client.PutAsync($"/api/pedidos/{order}/confirmar", null)).StatusCode);
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); Assert.Equal(2, await db.OutboxEvents.CountAsync());
        var handler = new Receiver(); using var http = new HttpClient(handler); var options = Options.Create(new WebhookOptions { Enabled = true, Url = "https://receiver.example/webhook", SigningKey = "test-only-hmac" }); var worker = new OutboxDispatcher(db, http, options);
        Assert.Equal(0, await worker.DispatchBatchAsync()); Assert.All(await db.OutboxEvents.AsNoTracking().ToListAsync(), e => { Assert.Equal("Pendiente", e.EstadoEnvio); Assert.Equal(1, e.Intentos); });
        Assert.Equal("Confirmado", (await db.Pedidos.FindAsync(order))!.Estado.ToString());
        await db.OutboxEvents.ExecuteUpdateAsync(s => s.SetProperty(e => e.ProximoIntentoUtc, DateTime.UtcNow.AddSeconds(-1))); handler.Success = true;
        Assert.Equal(2, await worker.DispatchBatchAsync()); Assert.Equal(0, await worker.DispatchBatchAsync()); Assert.Equal(4, handler.Bodies.Count);
    }
    [Fact]
    public async Task DraftRequiresAuthenticationOwnershipAndValidInput()
    {
        using var factory = new ApiFactory(); using var admin = factory.Client(); var (_, customer) = await Seed(admin); using var anonymous = factory.Client(null); using var stranger = factory.Client("Cliente", "999");
        Assert.Equal(401, (int)(await anonymous.PostAsJsonAsync("/api/pedidos/borrador-ia", new { texto = "2 remeras", clienteId = customer })).StatusCode); Assert.Equal(403, (int)(await stranger.PostAsJsonAsync("/api/pedidos/borrador-ia", new { texto = "2 remeras", clienteId = customer })).StatusCode); Assert.Equal(400, (int)(await admin.PostAsJsonAsync("/api/pedidos/borrador-ia", new { texto = "", clienteId = customer })).StatusCode);
    }
    [SqlServerFact]
    public async Task ConcurrentSameKeyHasOneReservation()
    {
        using var factory = new ApiFactory(); using var client = factory.Client(); var (product, customer) = await Seed(client); var replies = await Task.WhenAll(Create(client, product, customer, "concurrent"), Create(client, product, customer, "concurrent")); Assert.All(replies, r => Assert.Equal(201, (int)r.StatusCode)); Assert.Equal(await replies[0].Content.ReadAsStringAsync(), await replies[1].Content.ReadAsStringAsync()); using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); Assert.Single(await db.Pedidos.ToListAsync()); Assert.Equal(3, (await db.Productos.FindAsync(product))!.Stock);
    }
    [Fact]
    public async Task LowStockIsEmittedOnCrossingAndCanBeEmittedAgainAfterReplenishment()
    {
        using var factory = new ApiFactory(); using var client = factory.Client(); var (product, _) = await Seed(client);
        foreach (var quantity in new[] { -2, -1, 5, -4 })
            Assert.Equal(204, (int)(await client.PostAsJsonAsync($"/api/productos/{product}/ajustes-stock", new { tipoMovimiento = "AjusteManual", cantidad = quantity, motivo = "Control de umbral" })).StatusCode);
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); Assert.Equal(2, await db.OutboxEvents.CountAsync());
    }
    [Fact]
    public async Task DraftRateLimitReturnsProblemDetails()
    {
        using var factory = new ApiFactory(); using var client = factory.Client(); var (_, customer) = await Seed(client);
        for (var i = 0; i < 10; i++) Assert.Equal(200, (int)(await client.PostAsJsonAsync("/api/pedidos/borrador-ia", new { texto = "2 remeras negras L", clienteId = customer })).StatusCode);
        var limited = await client.PostAsJsonAsync("/api/pedidos/borrador-ia", new { texto = "2 remeras negras L", clienteId = customer }); Assert.Equal(429, (int)limited.StatusCode); Assert.Equal("application/problem+json", limited.Content.Headers.ContentType!.MediaType);
    }
    [Fact]
    public async Task ExhaustedAndAbandonedAttemptsAreNotRetriedIndefinitely()
    {
        using var factory = new ApiFactory(); using var client = factory.Client(); await Seed(client);
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>();
        var pending = OutboxFactory.Create("PedidoConfirmado", new { pedidoId = 1 }); var abandoned = OutboxFactory.Create("PedidoConfirmado", new { pedidoId = 2 }); abandoned.EstadoEnvio = "EnProceso"; abandoned.Intentos = 1; abandoned.LeaseId = Guid.NewGuid(); abandoned.LeaseUntilUtc = DateTime.UtcNow.AddMinutes(-1); db.OutboxEvents.AddRange(pending, abandoned); await db.SaveChangesAsync();
        var handler = new Receiver(); using var http = new HttpClient(handler); var worker = new OutboxDispatcher(db, http, Options.Create(new WebhookOptions { Enabled = true, Url = "https://receiver.example/webhook", SigningKey = "test-only-hmac", MaxAttempts = 1 }));
        Assert.Equal(0, await worker.DispatchBatchAsync()); Assert.Equal(0, await worker.DispatchBatchAsync()); Assert.Single(handler.Bodies); Assert.All(await db.OutboxEvents.AsNoTracking().ToListAsync(), e => Assert.Equal("Agotado", e.EstadoEnvio));
    }
    [SqlServerFact]
    public async Task ConcurrentWorkersClaimOneDeliveryAttempt()
    {
        using var factory = new ApiFactory(); using var client = factory.Client(); await Seed(client);
        using var firstScope = factory.Services.CreateScope(); using var secondScope = factory.Services.CreateScope(); var first = firstScope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); var second = secondScope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); first.OutboxEvents.Add(OutboxFactory.Create("PedidoConfirmado", new { pedidoId = 1 })); await first.SaveChangesAsync();
        var handler = new Receiver { Success = true }; using var http = new HttpClient(handler); var options = Options.Create(new WebhookOptions { Enabled = true, Url = "https://receiver.example/webhook", SigningKey = "test-only-hmac" }); var results = await Task.WhenAll(new OutboxDispatcher(first, http, options).DispatchBatchAsync(), new OutboxDispatcher(second, http, options).DispatchBatchAsync()); Assert.Equal(1, results.Sum()); Assert.Single(handler.Bodies);
    }
    private sealed class Receiver : HttpMessageHandler
    {
        public bool Success; public List<string> Bodies { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var body = await request.Content!.ReadAsStringAsync(token); Bodies.Add(body); Assert.Equal(OutboxDispatcher.Sign(body, "test-only-hmac"), request.Headers.GetValues("X-Webhook-Signature").Single()); var envelope = JsonDocument.Parse(body); Assert.Equal(envelope.RootElement.GetProperty("eventId").GetString(), request.Headers.GetValues("X-Webhook-Id").Single()); return new(Success ? HttpStatusCode.NoContent : HttpStatusCode.ServiceUnavailable);
        }
    }
}
