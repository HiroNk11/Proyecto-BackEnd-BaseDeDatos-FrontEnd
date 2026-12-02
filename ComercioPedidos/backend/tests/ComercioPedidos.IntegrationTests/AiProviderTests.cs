using System.Net;
using System.Text;
using System.Text.Json;
using ComercioPedidos.Application.Rules;
using ComercioPedidos.Application.Services;
using ComercioPedidos.Infrastructure.Services;
using Microsoft.Extensions.Options;

namespace ComercioPedidos.IntegrationTests;

public sealed class AiProviderTests
{
    private static readonly DraftCatalogProduct[] Catalog = [new(7, "Remera negra L", "negro l", 12000)];
    [Fact]
    public async Task StructuredOutputsUsesReadOnlyMinimalCatalogAndStrictSchema()
    {
        var handler = new Stub(async request =>
        {
            Assert.Equal("https://api.openai.com/v1/responses", request.RequestUri!.ToString());
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            Assert.False(body.RootElement.GetProperty("store").GetBoolean()); Assert.False(body.RootElement.TryGetProperty("tools", out _));
            var format = body.RootElement.GetProperty("text").GetProperty("format"); Assert.True(format.GetProperty("strict").GetBoolean()); Assert.Equal("json_schema", format.GetProperty("type").GetString());
            using var user = JsonDocument.Parse(body.RootElement.GetProperty("input")[1].GetProperty("content").GetString()!);
            var product = user.RootElement.GetProperty("catalogo")[0]; Assert.Equal(new[] { "id", "nombre", "variantes", "precio" }, product.EnumerateObject().Select(p => p.Name)); Assert.False(user.RootElement.TryGetProperty("clienteId", out _));
            return Success("{\"items\":[{\"textoOriginal\":\"2 remeras\",\"cantidad\":2,\"productoId\":7,\"candidatos\":[]}]}");
        });
        using var http = new HttpClient(handler); var parser = new OpenAiOrderDraftParser(http, Options.Create(new AiAssistantOptions { EnableExternalProvider = true, ApiKey = "test-fixture-not-a-real-key" })); var draft = await parser.ParseAsync("2 remeras", Catalog); Assert.Equal("llm", draft.ParserUtilizado); Assert.Equal(7, Assert.Single(draft.Items).ProductoId);
    }
    [Theory]
    [InlineData("http")]
    [InlineData("incomplete")]
    [InlineData("invalid-json")]
    [InlineData("refusal")]
    public async Task ProviderFailuresFallBackWithoutExposingTechnicalDetails(string failure)
    {
        var handler = new Stub(_ => Task.FromResult(failure switch
        {
            "http" => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
            "incomplete" => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"status\":\"incomplete\"}") },
            "refusal" => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"status\":\"completed\",\"output\":[{\"type\":\"message\",\"content\":[{\"type\":\"refusal\"}]}]}") },
            _ => Success("invalid json")
        }));
        using var http = new HttpClient(handler); var options = Options.Create(new AiAssistantOptions { EnableExternalProvider = true, ApiKey = "test-fixture-not-a-real-key" }); var parser = new ConfiguredOrderDraftParser(new(http, options), new(), options); var draft = await parser.ParseAsync("2 remeras negras L", Catalog); Assert.Equal("fallback", draft.ParserUtilizado); Assert.Single(draft.Warnings); Assert.Equal(7, Assert.Single(draft.Items).ProductoId);
    }
    [Fact]
    public async Task EmptyKeyNeverCallsExternalProvider()
    {
        using var http = new HttpClient(new Stub(_ => throw new InvalidOperationException("Unexpected external call"))); var options = Options.Create(new AiAssistantOptions()); var parser = new ConfiguredOrderDraftParser(new(http, options), new(), options); Assert.Equal("fallback", (await parser.ParseAsync("2 remeras negras L", Catalog)).ParserUtilizado);
    }
    [Fact]
    public async Task CallerCancellationIsNotConvertedToFallback()
    {
        using var cts = new CancellationTokenSource(); cts.Cancel(); using var http = new HttpClient(new Stub(_ => throw new InvalidOperationException())); var options = Options.Create(new AiAssistantOptions()); var parser = new ConfiguredOrderDraftParser(new(http, options), new(), options); await Assert.ThrowsAnyAsync<OperationCanceledException>(() => parser.ParseAsync("2 remeras", Catalog, cts.Token));
    }
    [Theory]
    [InlineData("http://example.com", false)]
    [InlineData("https://example.com", true)]
    [InlineData("https://user:password@example.com", false)]
    public void ProviderUrlsMustBeHttpsWithoutEmbeddedCredentials(string url, bool valid) => Assert.Equal(valid, new AiAssistantOptions { BaseUrl = url }.IsValid());
    [Fact]
    public void WebhookLocalHttpRequiresExplicitDevelopmentOptIn()
    {
        var options = new WebhookOptions { Enabled = true, Url = "http://localhost:5678/webhook/orders", AllowLocalHttp = true }; Assert.True(options.IsValid(true)); Assert.False(options.IsValid(false)); options.Url = "http://external.example"; Assert.False(options.IsValid(true));
    }
    private static HttpResponseMessage Success(string json) => new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(new { status = "completed", output = new[] { new { type = "message", content = new[] { new { type = "output_text", text = json } } } } }), Encoding.UTF8, "application/json") };
    private sealed class Stub(Func<HttpRequestMessage, Task<HttpResponseMessage>> action) : HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => action(request); }
}
