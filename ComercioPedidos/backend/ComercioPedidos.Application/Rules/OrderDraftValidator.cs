using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Entitites;
using ComercioPedidos.Application.Exceptions;
using ComercioPedidos.Application.Services;

namespace ComercioPedidos.Application.Rules;

public static class OrderDraftValidator
{
    public static OrderDraftDto Validate(int clienteId, ParsedOrderDraft parsed, IReadOnlyList<Producto> activeProducts)
    {
        if (parsed.Items.Count > 100) throw new ReglaNegocioException("El borrador excede los 100 ítems permitidos.");
        var catalog = activeProducts.Where(p => p.Activo).ToDictionary(p => p.Id);
        var result = new OrderDraftDto { ClienteId = clienteId, ParserUtilizado = parsed.ParserUtilizado, Warnings = parsed.Warnings.ToList() };
        var normalized = parsed.Items.Where(l => l.ProductoId.HasValue).GroupBy(l => l.ProductoId).Select(group =>
        {
            var sum = group.Sum(l => (long)l.Cantidad);
            return new ParsedDraftLine(string.Join("; ", group.Select(l => l.TextoOriginal)), sum > int.MaxValue || sum < int.MinValue || group.Any(l => l.Cantidad <= 0) ? 0 : (int)sum, group.Key, []);
        }).Concat(parsed.Items.Where(l => !l.ProductoId.HasValue));
        foreach (var line in normalized)
        {
            var item = new OrderDraftItemDto { TextoOriginal = line.TextoOriginal, Cantidad = line.Cantidad };
            if (line.ProductoId is int id && catalog.TryGetValue(id, out var product))
            {
                item.ProductoId = id; item.NombreProducto = product.Nombre; item.PrecioUnitario = product.Precio; item.StockDisponible = Math.Max(0, product.Stock);
                if (line.Cantidad <= 0) { item.Estado = "cantidad_invalida"; item.Warnings.Add("Ingresá una cantidad positiva dentro del rango permitido."); }
                else
                {
                    try { item.Subtotal = PedidoRules.Subtotal(product.Precio, line.Cantidad); }
                    catch (ReglaNegocioException) { item.Estado = "cantidad_invalida"; item.Warnings.Add("El precio o el importe del ítem está fuera del rango permitido."); }
                    if (line.Cantidad > item.StockDisponible) { item.Estado = "stock_insuficiente"; item.Warnings.Add($"Stock insuficiente: pediste {line.Cantidad}, hay {item.StockDisponible} disponibles. Ajustá la cantidad o quitá el ítem."); }
                }
                if (item.Warnings.Count == 0) { item.Estado = "ok"; result.ItemsResueltos.Add(item); result.TotalEstimado += item.Subtotal; }
                else result.ItemsConAdvertencia.Add(item);
            }
            else
            {
                item.Candidatos = line.Candidatos.Distinct().Where(catalog.ContainsKey).Select(id => catalog[id]).Take(5).Select(p => new DraftCandidateDto { ProductoId = p.Id, NombreProducto = p.Nombre, PrecioUnitario = p.Precio, StockDisponible = Math.Max(0, p.Stock) }).ToList();
                if (item.Candidatos.Count > 0) { item.Estado = "ambiguo"; item.Warnings.Add("Producto ambiguo: seleccioná una variante del catálogo."); result.ItemsConAdvertencia.Add(item); }
                else { item.Estado = "no_encontrado"; item.Warnings.Add($"No se encontró coincidencia activa para '{line.TextoOriginal}'. Revisá el nombre, talle y color."); result.ItemsNoReconocidos.Add(item); }
            }
        }
        if (result.TotalEstimado > PedidoRules.ImporteMaximo) throw new ReglaNegocioException("El total del borrador excede el límite permitido.");
        return result;
    }
}
