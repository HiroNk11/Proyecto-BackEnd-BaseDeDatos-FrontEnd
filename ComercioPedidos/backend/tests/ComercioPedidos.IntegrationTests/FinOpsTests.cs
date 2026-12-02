using ComercioPedidos.Application.Rules;
using ComercioPedidos.Application.Services;
using ComercioPedidos.Infrastructure.Services;
using Microsoft.Extensions.Options;

namespace ComercioPedidos.IntegrationTests;

public sealed class FinOpsTests
{
    [Fact]
    public async Task AnAmbientApiKeyDoesNotEnableExternalLlmCalls()
    {
        using var http = new HttpClient(new RejectNetwork());
        var options = Options.Create(new AiAssistantOptions { ApiKey = "test-only-not-real" });
        var external = new OpenAiOrderDraftParser(http, options);
        var parser = new ConfiguredOrderDraftParser(external, new DeterministicOrderDraftParser(), options);
        DraftCatalogProduct[] catalog = [new(1, "Remera negra L", "negro l", 12000)];
        Assert.Equal("fallback", (await parser.ParseAsync("2 remeras negras L", catalog)).ParserUtilizado);
        await Assert.ThrowsAsync<InvalidOperationException>(() => external.ParseAsync("2 remeras", catalog));
    }
    [Fact]
    public void PaymentDefaultsAreSimulatedEvenWithAnAmbientKey()
    {
        var options = new MercadoPagoOptions { AccessToken = "TEST-not-real" };
        Assert.True(options.Simulated); Assert.True(options.UseSandbox);
        options.AccessToken = "APP_USR-test-fixture-not-real";
        Assert.False(options.IsValid(production: false));
        options.EnableExternalProvider = true; options.UseSandbox = false;
        Assert.False(options.IsValid(production: false));
    }
    private sealed class RejectNetwork : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new Xunit.Sdk.XunitException("Unexpected outbound request in default mode");
    }
}
