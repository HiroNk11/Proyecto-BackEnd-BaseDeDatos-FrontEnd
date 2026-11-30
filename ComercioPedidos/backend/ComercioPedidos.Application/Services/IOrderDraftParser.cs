using ComercioPedidos.Application.DTO;

namespace ComercioPedidos.Application.Services;

public sealed record DraftCatalogProduct(int Id, string Nombre, string Variantes, decimal Precio);
public sealed record ParsedDraftLine(string TextoOriginal, int Cantidad, int? ProductoId, IReadOnlyList<int> Candidatos);
public sealed record ParsedOrderDraft(IReadOnlyList<ParsedDraftLine> Items, string ParserUtilizado, IReadOnlyList<string> Warnings);
public interface IOrderDraftParser
{
    Task<ParsedOrderDraft> ParseAsync(string texto, IReadOnlyList<DraftCatalogProduct> catalog, CancellationToken cancellationToken = default);
}
public interface IOrderDraftService
{
    Task<OrderDraftDto> CreateAsync(CreateOrderDraftRequest request, CancellationToken cancellationToken = default);
}
