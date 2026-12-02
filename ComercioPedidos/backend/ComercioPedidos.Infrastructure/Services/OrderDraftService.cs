using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Exceptions;
using ComercioPedidos.Application.Rules;
using ComercioPedidos.Application.Services;
using ComercioPedidos.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ComercioPedidos.Infrastructure.Services;

public sealed class OrderDraftService(ComercioPedidosDbContext context, IOrderDraftParser parser, IOptions<AiAssistantOptions> options) : IOrderDraftService
{
    public async Task<OrderDraftDto> CreateAsync(CreateOrderDraftRequest request, CancellationToken cancellationToken = default)
    {
        if (options.Value.Mode == "Disabled") throw new AssistantDisabledException();
        var text = OrderDraftScopeGuard.Validate(request.Texto);
        var cliente = await context.Clientes.AsNoTracking().SingleOrDefaultAsync(c => c.Id == request.ClienteId, cancellationToken) ?? throw new NotFoundException("El cliente no existe.");
        if (!cliente.Activo) throw new ReglaNegocioException("El cliente no está activo.");
        var products = await context.Productos.AsNoTracking().Where(p => p.Activo).OrderBy(p => p.Id).Take(401).ToListAsync(cancellationToken);
        if (products.Count > 400) throw new ReglaNegocioException("El asistente admite un catálogo de hasta 400 productos activos. Reducí el catálogo antes de usar este flujo.");
        var catalog = products.Select(p => new DraftCatalogProduct(p.Id, p.Nombre, DeterministicOrderDraftParser.Variants(p.Nombre + " " + p.Descripcion), p.Precio)).ToList();
        OrderDraftScopeGuard.EnsureOrderIntent(text, catalog);
        var parsed = await parser.ParseAsync(text, catalog, cancellationToken);
        // Refresh after a potentially slow LLM call. Prices and availability always
        // come from the database; none of these reads tracks or mutates an entity.
        var current = await context.Productos.AsNoTracking().Where(p => p.Activo).OrderBy(p => p.Id).Take(401).ToListAsync(cancellationToken);
        if (current.Count > 400) throw new ReglaNegocioException("El catálogo cambió y excede el límite del asistente. Actualizá los datos.");
        return OrderDraftValidator.Validate(request.ClienteId, parsed, current);
    }
}
