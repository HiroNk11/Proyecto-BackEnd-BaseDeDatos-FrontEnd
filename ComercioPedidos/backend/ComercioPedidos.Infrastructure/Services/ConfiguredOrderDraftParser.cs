using ComercioPedidos.Application.Rules;
using ComercioPedidos.Application.Services;
using Microsoft.Extensions.Options;

namespace ComercioPedidos.Infrastructure.Services;

public sealed class ConfiguredOrderDraftParser(OpenAiOrderDraftParser llm, DeterministicOrderDraftParser fallback, IOptions<AiAssistantOptions> options) : IOrderDraftParser
{
    public async Task<ParsedOrderDraft> ParseAsync(string texto, IReadOnlyList<DraftCatalogProduct> catalog, CancellationToken cancellationToken = default)
    {
        if (!options.Value.EnableExternalProvider || options.Value.Provider == "Fallback" || string.IsNullOrWhiteSpace(options.Value.ApiKey) || catalog.Count == 0) return await fallback.ParseAsync(texto, catalog, cancellationToken);
        try { return await llm.ParseAsync(texto, catalog, cancellationToken); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException or InvalidDataException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
        {
            var local = await fallback.ParseAsync(texto, catalog, cancellationToken);
            return local with { Warnings = ["No se pudo usar el proveedor IA. Se generó un borrador con el parser local; revisá las coincidencias."] };
        }
    }
}
