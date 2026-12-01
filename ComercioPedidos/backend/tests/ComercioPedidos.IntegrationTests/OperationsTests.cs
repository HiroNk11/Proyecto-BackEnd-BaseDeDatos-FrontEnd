using System.Net.Http.Json;
using System.Text.Json;
using ComercioPedidos.API.Operations;
using ComercioPedidos.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ComercioPedidos.IntegrationTests;

public sealed class OperationsTests
{
    [Fact]
    public async Task AnonymousLivenessAndReadinessAreHealthyAndNotCached()
    {
        using var factory = new ApiFactory(); using var client = factory.Client(null);
        foreach (var path in new[] { "/health/live", "/health/ready" })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(200, (int)response.StatusCode);
            Assert.Equal("Healthy", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
            Assert.True(response.Headers.CacheControl!.NoStore);
        }
    }

    [Fact]
    public async Task ReadinessFailureDoesNotBreakLivenessOrLeakConnectionDetails()
    {
        var check = new UnavailableDatabase();
        using var factory = new ApiFactory(services => services.Configure<HealthCheckServiceOptions>(options =>
        {
            options.Registrations.Clear();
            options.Registrations.Add(new HealthCheckRegistration("sql-server", _ => check, null, ["ready"]));
        }));
        using var client = factory.Client(null);
        Assert.Equal(200, (int)(await client.GetAsync("/health/live")).StatusCode);
        Assert.Equal(0, check.Calls);
        using var ready = await client.GetAsync("/health/ready");
        Assert.Equal(503, (int)ready.StatusCode); Assert.Equal(1, check.Calls);
        var body = await ready.Content.ReadAsStringAsync(); Assert.Contains("Unhealthy", body); Assert.DoesNotContain("private-password", body);
    }

    [Fact]
    public async Task MissingCorrelationGetsANewIdentifierPerRequest()
    {
        using var factory = new ApiFactory(); using var client = factory.Client(null);
        var first = (await client.GetAsync("/health/live")).Headers.GetValues("X-Correlation-ID").Single();
        var second = (await client.GetAsync("/health/live")).Headers.GetValues("X-Correlation-ID").Single();
        Assert.True(Guid.TryParseExact(first, "N", out _)); Assert.NotEqual(first, second);
    }

    [Theory]
    [InlineData("safe-id_1.abc", true)]
    [InlineData("unsafe id", false)]
    [InlineData("unsafe/identifier", false)]
    public async Task CorrelationAcceptsOnlyBoundedSafeValues(string value, bool accepted)
    {
        using var factory = new ApiFactory(); using var client = factory.Client(null);
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Correlation-ID", value);
        var response = await client.GetAsync("/health/live"); var actual = response.Headers.GetValues("X-Correlation-ID").Single();
        if (accepted) Assert.Equal(value, actual); else { Assert.NotEqual(value, actual); Assert.True(Guid.TryParseExact(actual, "N", out _)); }
    }

    [Fact]
    public async Task OversizedAndMultipleCorrelationValuesAreReplaced()
    {
        using var factory = new ApiFactory(); using var client = factory.Client(null);
        foreach (var values in new[] { new[] { new string('a', 65) }, new[] { "first", "second" } })
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/health/live"); request.Headers.TryAddWithoutValidation("X-Correlation-ID", values);
            var response = await client.SendAsync(request); Assert.True(Guid.TryParseExact(response.Headers.GetValues("X-Correlation-ID").Single(), "N", out _));
        }
    }

    [Theory]
    [InlineData("/api/productos", null, 401)]
    [InlineData("/missing-resource", "Admin", 404)]
    public async Task ErrorResponsesIncludeCorrelationHeaderAndProblemExtension(string path, string? role, int status)
    {
        using var factory = new ApiFactory(); using var client = factory.Client(role);
        client.DefaultRequestHeaders.Add("X-Correlation-ID", "support-request-42");
        using var response = await client.GetAsync(path); Assert.Equal(status, (int)response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(); Assert.Equal("support-request-42", problem.GetProperty("correlationId").GetString());
        Assert.Equal("support-request-42", response.Headers.GetValues("X-Correlation-ID").Single());
    }

    [Fact]
    public async Task AuthenticationLimitReturns429ProblemDetailsWithRetryAfterWithoutBlockingHealthOrAuthenticatedUsers()
    {
        using var factory = new ApiFactory(services => services.Configure<OperationalRateLimitOptions>(options => options.AuthenticationPermitLimit = 2));
        using var client = factory.Client(null);
        for (var index = 0; index < 2; index++) Assert.Equal(401, (int)(await client.GetAsync("/api/productos")).StatusCode);
        using var rejected = await client.GetAsync("/api/productos"); Assert.Equal(429, (int)rejected.StatusCode);
        Assert.Equal("application/problem+json", rejected.Content.Headers.ContentType!.MediaType);
        Assert.True(rejected.Headers.RetryAfter!.Delta > TimeSpan.Zero);
        var problem = await rejected.Content.ReadFromJsonAsync<JsonElement>(); Assert.Equal(429, problem.GetProperty("status").GetInt32());
        Assert.Equal("Demasiadas solicitudes", problem.GetProperty("title").GetString()); Assert.Equal(rejected.Headers.GetValues("X-Correlation-ID").Single(), problem.GetProperty("correlationId").GetString());
        Assert.Equal(200, (int)(await client.GetAsync("/health/live")).StatusCode);
        using var authenticated = factory.Client(); Assert.Equal(200, (int)(await authenticated.GetAsync("/api/productos")).StatusCode);
    }

    [Fact]
    public async Task DraftQuotaIsConfigurableAndPartitionedByAuthenticatedSubject()
    {
        using var factory = new ApiFactory(services => services.Configure<OperationalRateLimitOptions>(options => options.AiDraftPermitLimit = 2));
        using var client = factory.Client();
        for (var index = 0; index < 2; index++) Assert.Equal(400, (int)(await client.PostAsJsonAsync("/api/pedidos/borrador-ia", new { })).StatusCode);
        using var limited = await client.PostAsJsonAsync("/api/pedidos/borrador-ia", new { }); Assert.Equal(429, (int)limited.StatusCode);
        Assert.Equal("application/problem+json", limited.Content.Headers.ContentType!.MediaType);
        using var differentUser = factory.Client(); differentUser.DefaultRequestHeaders.Add("X-Test-User", "different-user");
        Assert.Equal(400, (int)(await differentUser.PostAsJsonAsync("/api/pedidos/borrador-ia", new { })).StatusCode);
    }

    [Fact]
    public async Task OptInSeedHasAuditAndDoesNotDuplicateOrMixWithExistingData()
    {
        using var factory = new ApiFactory(); using var client = factory.Client(); using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>();
        await DatabaseInitializer.SeedDemoAsync(db); await DatabaseInitializer.SeedDemoAsync(db);
        Assert.Equal(3, await db.Productos.CountAsync()); Assert.Equal(1, await db.Clientes.CountAsync()); Assert.Equal(2, await db.MovimientosStock.CountAsync());
        Assert.Equal(2, await db.Productos.CountAsync(product => product.Stock <= product.StockMinimo));
        Assert.Equal(2, await db.OutboxEvents.CountAsync());
        Assert.All(await db.MovimientosStock.ToListAsync(), movement => Assert.Equal("sistema:demo-seed", movement.UsuarioId));
    }

    private sealed class UnavailableDatabase : IHealthCheck
    {
        public int Calls;
        public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(HealthCheckResult.Unhealthy("Server=internal;Password=private-password")); }
    }
}
