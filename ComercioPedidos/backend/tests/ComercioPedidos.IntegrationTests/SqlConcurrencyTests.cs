using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Enum;
using ComercioPedidos.Application.Enums;
using ComercioPedidos.Application.Rules;
using ComercioPedidos.Application.Services;
using ComercioPedidos.Infrastructure.Data;
using ComercioPedidos.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ComercioPedidos.IntegrationTests;

public sealed class SqlConcurrencyTests
{
    private const int Contenders = 5;
    private const string Secret = "sql-race-fixture-only-not-a-provider-credential";

    [SqlServerFact]
    public async Task LastUnitRaceCommitsOneOrderAndReturnsFourProblemDetailsConflicts()
    {
        var gate = new ReadBarrier("Productos", Contenders);
        using var factory = Factory(gate);
        using var client = factory.Client();
        var (product, customer) = await Seed(client);
        gate.Arm();

        var replies = await Task.WhenAll(Enumerable.Range(0, Contenders)
            .Select(_ => Create(client, product, customer)));
        try
        {
            Assert.Equal(Contenders, gate.Contexts.Count);
            Assert.Single(replies, r => r.StatusCode == HttpStatusCode.Created);
            foreach (var reply in replies.Where(r => r.StatusCode != HttpStatusCode.Created))
            {
                Assert.Equal(HttpStatusCode.Conflict, reply.StatusCode);
                Assert.Equal("application/problem+json", reply.Content.Headers.ContentType?.MediaType);
                var problem = await reply.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal(409, problem.GetProperty("status").GetInt32());
            }
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>();
            Assert.True(db.Database.IsSqlServer());
            Assert.Equal(0, (await db.Productos.AsNoTracking().SingleAsync(p => p.Id == product)).Stock);
            Assert.False(await db.Productos.AnyAsync(p => p.Stock < 0));
            var order = await db.Pedidos.AsNoTracking().SingleAsync();
            Assert.Equal(EstadoPedido.Pendiente, order.Estado);
            Assert.Single(await db.DetallesPedidos.ToListAsync());
            Assert.Equal(1, await db.MovimientosStock.CountAsync(m => m.TipoMovimiento == ClaseMovimientoStock.ReservaPorPedido));
            Assert.Equal(1, await db.HistorialEstadosPedidos.CountAsync());
            Assert.Equal(1, await db.OutboxEvents.CountAsync(e => e.EventType == "StockBajoDetectado"));
        }
        finally { foreach (var reply in replies) reply.Dispose(); }
    }

    [SqlServerFact]
    public async Task SameIdempotencyKeyRaceReplaysOneOrderAndOneStockReservation()
    {
        var gate = new ReadBarrier("IdempotencyRecords", Contenders);
        using var factory = Factory(gate);
        using var client = factory.Client();
        var (product, customer) = await Seed(client);
        gate.Arm();
        var replies = await Task.WhenAll(Enumerable.Range(0, Contenders)
            .Select(_ => Create(client, product, customer, "same-sql-race-key")));
        try
        {
            Assert.Equal(Contenders, gate.Contexts.Count);
            Assert.All(replies, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
            var ids = await Task.WhenAll(replies.Select(r => r.Content.ReadFromJsonAsync<int>()));
            Assert.Single(ids.Distinct());
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>();
            Assert.True(db.Database.IsSqlServer());
            Assert.Single(await db.Pedidos.ToListAsync());
            var record = await db.IdempotencyRecords.AsNoTracking().SingleAsync();
            Assert.Equal(ids[0], record.PedidoId);
            Assert.Equal("test-user", record.UsuarioId);
            Assert.Equal(JsonSerializer.Serialize(ids[0]), record.ResponsePayload);
            Assert.Equal(0, (await db.Productos.FindAsync(product))!.Stock);
            Assert.Equal(1, await db.MovimientosStock.CountAsync(m => m.TipoMovimiento == ClaseMovimientoStock.ReservaPorPedido));
            Assert.Equal(1, await db.HistorialEstadosPedidos.CountAsync());
            Assert.Equal(1, await db.OutboxEvents.CountAsync(e => e.EventType == "StockBajoDetectado"));
        }
        finally { foreach (var reply in replies) reply.Dispose(); }
    }

    [SqlServerFact]
    public async Task SignedWebhookRaceCommitsOnePaymentAuditConfirmationAndOutboxEvent()
    {
        var gate = new ReadBarrier("WebhookPagoLogs", Contenders);
        var gateway = new LocalGateway();
        using var factory = Factory(gate, gateway);
        using var client = factory.Client();
        var (product, customer) = await Seed(client);
        using var created = await Create(client, product, customer);
        created.EnsureSuccessStatusCode();
        var id = await created.Content.ReadFromJsonAsync<int>();
        using var preference = await client.PostAsync($"/api/pedidos/{id}/preferencia-pago", null);
        preference.EnsureSuccessStatusCode();
        using var webhookClient = factory.Client(null);
        gate.Arm();
        var replies = await Task.WhenAll(Enumerable.Range(0, Contenders).Select(async i =>
        {
            var requestId = $"delivery-{i}";
            const string paymentId = "sql-race-payment";
            const string timestamp = "1700000000000";
            using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/webhooks/mercadopago?data.id={paymentId}")
            {
                Content = JsonContent.Create(new { data = new { id = "untrusted-body" }, status = "rejected" })
            };
            request.Headers.Add("x-request-id", requestId);
            request.Headers.Add("x-signature", $"ts={timestamp},v1={MercadoPagoSignature.Sign(paymentId, requestId, timestamp, Secret)}");
            return await webhookClient.SendAsync(request);
        }));
        try
        {
            Assert.Equal(Contenders, gate.Contexts.Count);
            Assert.All(replies, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
            Assert.Equal(Contenders, gateway.Fetches);
            Assert.Equal(1, gateway.Creates);
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>();
            Assert.True(db.Database.IsSqlServer());
            var payment = await db.PagosPedidos.AsNoTracking().SingleAsync();
            Assert.Equal("Aprobado", payment.EstadoPago);
            Assert.Equal("sql-race-payment", payment.PagoId);
            Assert.Equal(EstadoPedido.Confirmado, (await db.Pedidos.FindAsync(id))!.Estado);
            var audit = await db.WebhookPagoLogs.AsNoTracking().SingleAsync();
            Assert.True(audit.Verificado);
            Assert.Equal("approved", audit.Status);
            Assert.Equal(1, await db.HistorialEstadosPedidos.CountAsync(h => h.EstadoNuevo == EstadoPedido.Confirmado));
            Assert.Equal(2, await db.HistorialEstadosPedidos.CountAsync());
            Assert.Equal(1, await db.OutboxEvents.CountAsync(e => e.EventType == "PedidoConfirmado"));
            Assert.Equal(2, await db.OutboxEvents.CountAsync());
            Assert.Equal(0, (await db.Productos.FindAsync(product))!.Stock);
            Assert.Equal(1, await db.MovimientosStock.CountAsync(m => m.TipoMovimiento == ClaseMovimientoStock.ReservaPorPedido));
        }
        finally { foreach (var reply in replies) reply.Dispose(); }
    }

    private static ApiFactory Factory(ReadBarrier gate, LocalGateway? gateway = null) => new(services =>
    {
        services.ConfigureDbContext<ComercioPedidosDbContext>(options => options.AddInterceptors(gate));
        if (gateway is null) return;
        services.RemoveAll<IPaymentGateway>();
        services.AddSingleton<IPaymentGateway>(gateway);
        services.PostConfigure<MercadoPagoOptions>(options => options.WebhookSecret = Secret);
    });

    private static async Task<(int Product, int Customer)> Seed(HttpClient client)
    {
        using var product = await client.PostAsJsonAsync("/api/productos", new { nombre = "Ãšltima remera negra L", precio = 100, stock = 1, stockMinimo = 0, activo = true });
        product.EnsureSuccessStatusCode();
        using var customer = await client.PostAsJsonAsync("/api/clientes", new { nombre = "Ana", apellido = "SQL fixture", email = "sql-race@example.invalid", activo = true });
        customer.EnsureSuccessStatusCode();
        return ((await product.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32(),
            (await customer.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32());
    }

    private static async Task<HttpResponseMessage> Create(HttpClient client, int product, int customer, string? key = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/pedidos")
        {
            Content = JsonContent.Create(new { clienteId = customer, detalles = new[] { new { productoId = product, cantidad = 1 } } })
        };
        if (key is not null) request.Headers.Add("Idempotency-Key", key);
        return await client.SendAsync(request);
    }

    // Test-only rendezvous: all independent request DbContexts complete the
    // relevant SQL read before any can continue. No sleep or serialized HTTP loop.
    private sealed class ReadBarrier(string table, int participants) : DbCommandInterceptor
    {
        private readonly TaskCompletionSource released = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int armed;
        public ConcurrentDictionary<Guid, byte> Contexts { get; } = new();
        public void Arm() => Volatile.Write(ref armed, 1);
        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (Volatile.Read(ref armed) == 0 || !command.CommandText.Contains($"FROM [{table}]", StringComparison.Ordinal)) return result;
            Contexts.TryAdd(eventData.Context!.ContextId.InstanceId, 0);
            if (Contexts.Count == participants)
            {
                Volatile.Write(ref armed, 0);
                released.TrySetResult();
            }
            await released.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            return result;
        }
    }

    // No real payment API, network handler, credentials or SDK involved.
    private sealed class LocalGateway : IPaymentGateway
    {
        public bool Simulated => true;
        public int Creates;
        public int Fetches;
        private PaymentPreferenceRequest? request;
        public Task<PreferenciaPagoDto> CreatePreferenceAsync(PaymentPreferenceRequest value, CancellationToken ct)
        {
            Interlocked.Increment(ref Creates);
            request = value;
            return Task.FromResult(new PreferenciaPagoDto("sql-race-preference", "/pedidos?checkout=simulado", null, "simulated"));
        }
        public Task<VerifiedPayment> GetPaymentAsync(string id, CancellationToken ct)
        {
            Interlocked.Increment(ref Fetches);
            var original = request!;
            return Task.FromResult(new VerifiedPayment(id, "approved", original.Items.Sum(i => i.Precio * i.Cantidad), "ARS", original.PedidoId.ToString(), original.CorrelationId, DateTime.UtcNow, "fixture", false));
        }
    }
}
