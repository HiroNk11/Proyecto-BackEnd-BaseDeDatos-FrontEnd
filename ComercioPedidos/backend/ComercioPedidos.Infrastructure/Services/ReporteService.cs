using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Rules;
using ComercioPedidos.Application.Services;
using ComercioPedidos.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ComercioPedidos.Infrastructure.Services;

public sealed class ReporteService(ComercioPedidosDbContext context) : IReporteService
{
    private static PeriodoReporte Periodo(ReporteFiltroDto f) => ReporteRules.Periodo(f, DateOnly.FromDateTime(DateTime.UtcNow));
    private async Task<List<PedidoReporteFila>> Pedidos(ReporteFiltroDto f, PeriodoReporte periodo, CancellationToken ct)
    {
        var inicio = periodo.Desde.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var fin = periodo.Hasta.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var query = context.DetallesPedidos.AsNoTracking().Where(d => d.Pedido!.Fecha >= inicio && d.Pedido.Fecha < fin);
        if (f.Estado.HasValue) query = query.Where(d => d.Pedido!.Estado == f.Estado.Value);
        if (f.ProductoId.HasValue) query = query.Where(d => d.ProductoId == f.ProductoId.Value);
        var filas = await query.OrderBy(d => d.Pedido!.Fecha).ThenBy(d => d.PedidoId).ThenBy(d => d.Id)
            .Select(d => new PedidoReporteFila(d.PedidoId, d.Pedido!.Fecha, d.Pedido.ClienteId, d.Pedido.Cliente!.Nombre + " " + d.Pedido.Cliente.Apellido, d.Pedido.Estado, d.ProductoId, d.Producto!.Nombre, d.Cantidad, d.PrecioUnitario))
            .Take(ReporteRules.LimiteFilas + 1).ToListAsync(ct);
        ReporteRules.ValidarFilas(filas.Count);
        return filas;
    }
    public async Task<ResumenReporteDto> ResumenAsync(ReporteFiltroDto filtros, CancellationToken cancellationToken)
    {
        var periodo = Periodo(filtros);
        var filas = await Pedidos(filtros, periodo, cancellationToken);
        var stockBajo = await context.Productos.AsNoTracking().CountAsync(p => p.Activo && p.Stock <= p.StockMinimo && (!filtros.ProductoId.HasValue || p.Id == filtros.ProductoId), cancellationToken);
        var resumen = ReporteRules.Calcular(periodo, filas, stockBajo);
        var top = new List<ProductoVendidoDto>();
        var inicio = periodo.Desde.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var fin = periodo.Hasta.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        foreach (var producto in resumen.TopProductos)
        {
            var movimientos = context.MovimientosStock.AsNoTracking().Where(m => m.ProductoId == producto.ProductoId);
            var inicial = await movimientos.Where(m => m.Fecha < inicio).OrderByDescending(m => m.Fecha).ThenByDescending(m => m.Id).Select(m => (int?)m.StockPosterior).FirstOrDefaultAsync(cancellationToken);
            var cierre = await movimientos.Where(m => m.Fecha < fin).OrderByDescending(m => m.Fecha).ThenByDescending(m => m.Id).Select(m => (int?)m.StockPosterior).FirstOrDefaultAsync(cancellationToken);
            var primero = await movimientos.OrderBy(m => m.Fecha).ThenBy(m => m.Id).Select(m => (int?)m.StockAnterior).FirstOrDefaultAsync(cancellationToken);
            decimal? promedio = primero.HasValue ? ((decimal)(inicial ?? primero.Value) + (cierre ?? primero.Value)) / 2 : null;
            top.Add(producto with { StockPromedio = promedio, RotacionStock = promedio > 0 ? decimal.Round(producto.UnidadesVendidas / promedio.Value, 4) : null });
        }
        return resumen with { TopProductos = top };
    }
    public async Task<ArchivoReporteDto> ExportarPedidosAsync(ReporteFiltroDto filtros, string formato, CancellationToken cancellationToken)
    {
        ReporteRules.ValidarFormato(formato);
        var periodo = Periodo(filtros);
        var filas = await Pedidos(filtros, periodo, cancellationToken);
        string[] cabeceras = ["Pedido", "Fecha UTC", "Cliente ID", "Cliente", "Estado", "Producto ID", "Producto", "Cantidad", "Precio unitario", "Subtotal línea"];
        return ReportFileWriter.Create("pedidos", formato, periodo, cabeceras, filas.Select(f => (IReadOnlyList<object?>)[f.PedidoId, Utc(f.FechaUtc), f.ClienteId, f.Cliente, f.Estado.ToString(), f.ProductoId, f.Producto, f.Cantidad, f.PrecioUnitario, f.PrecioUnitario * f.Cantidad]));
    }
    public async Task<ArchivoReporteDto> ExportarMovimientosAsync(ReporteFiltroDto filtros, string formato, CancellationToken cancellationToken)
    {
        ReporteRules.ValidarFormato(formato);
        var periodo = Periodo(filtros);
        var inicio = periodo.Desde.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var fin = periodo.Hasta.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var query = context.MovimientosStock.AsNoTracking().Where(m => m.Fecha >= inicio && m.Fecha < fin);
        if (filtros.ProductoId.HasValue) query = query.Where(m => m.ProductoId == filtros.ProductoId.Value);
        // Initial/manual inventory movements have no order: exclude them only when an order-state filter is explicitly requested.
        if (filtros.Estado.HasValue) query = query.Where(m => m.PedidoId.HasValue && context.Pedidos.Any(p => p.Id == m.PedidoId && p.Estado == filtros.Estado.Value));
        var filas = await query.OrderBy(m => m.Fecha).ThenBy(m => m.Id).Select(m => new { m.Id, m.Fecha, m.ProductoId, Producto = m.Producto!.Nombre, m.PedidoId, m.TipoMovimiento, m.Cantidad, m.StockAnterior, m.StockPosterior, m.Motivo, m.UsuarioId }).Take(ReporteRules.LimiteFilas + 1).ToListAsync(cancellationToken);
        ReporteRules.ValidarFilas(filas.Count);
        string[] cabeceras = ["Movimiento", "Fecha UTC", "Producto ID", "Producto", "Pedido", "Tipo de movimiento", "Cantidad", "Stock anterior", "Stock nuevo", "Motivo", "Responsable"];
        return ReportFileWriter.Create("movimientos-stock", formato, periodo, cabeceras, filas.Select(f => (IReadOnlyList<object?>)[f.Id, Utc(f.Fecha), f.ProductoId, f.Producto, f.PedidoId, f.TipoMovimiento.ToString(), f.Cantidad, f.StockAnterior, f.StockPosterior, f.Motivo, f.UsuarioId]));
    }
    private static string Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", System.Globalization.CultureInfo.InvariantCulture);
}
