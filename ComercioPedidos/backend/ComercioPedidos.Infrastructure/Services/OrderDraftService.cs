using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Exceptions;
using ComercioPedidos.Application.Rules;
using ComercioPedidos.Application.Services;
using ComercioPedidos.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ComercioPedidos.Infrastructure.Services;

public sealed class OrderDraftService(ComercioPedidosDbContext context, IOrderDraftParser parser) : IOrderDraftService
{
    public async Task<OrderDraftDto> CreateAsync(CreateOrderDraftRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Texto) || request.Texto.Length is < 3 or > 4000) throw new ReglaNegocioException("Ingresá entre 3 y 4000 caracteres.");
        var cliente = await context.Clientes.AsNoTracking().SingleOrDefaultAsync(c => c.Id == request.ClienteId, cancellationToken) ?? throw new NotFoundException("El cliente no existe.");
        if (!cliente.Activo) throw new ReglaNegocioException("El cliente no está activo.");
        var products = await context.Productos.AsNoTracking().Where(p => p.Activo).OrderBy(p => p.Id).Take(401).ToListAsync(cancellationToken);
        if (products.Count > 400) throw new ReglaNegocioException("El asistente admite un catálogo de hasta 400 productos activos. Reducí el catálogo antes de usar este flujo.");
        var catalog = products.Select(p => new DraftCatalogProduct(p.Id, p.Nombre, DeterministicOrderDraftParser.Variants(p.Nombre + " " + p.Descripcion), p.Precio)).ToList();
        var parsed = await parser.ParseAsync(request.Texto, catalog, cancellationToken);
        // Refresh after a potentially slow LLM call. Prices and availability always
        // come from the database; none of these reads tracks or mutates an entity.
        var current = await context.Productos.AsNoTracking().Where(p => p.Activo).OrderBy(p => p.Id).Take(401).ToListAsync(cancellationToken);
        if (current.Count > 400) throw new ReglaNegocioException("El catálogo cambió y excede el límite del asistente. Actualizá los datos.");
        return OrderDraftValidator.Validate(request.ClienteId, parsed, current);
    }
}
