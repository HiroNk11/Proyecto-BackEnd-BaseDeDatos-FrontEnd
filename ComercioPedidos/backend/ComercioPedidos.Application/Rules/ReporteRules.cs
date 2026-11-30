using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Enums;
using ComercioPedidos.Application.Exceptions;
namespace ComercioPedidos.Application.Rules;

public static class ReporteRules
{
    public const int LimiteFilas = 50000;
    public static PeriodoReporte Periodo(ReporteFiltroDto filtros, DateOnly hoy)
    {
        var hasta = filtros.Hasta ?? hoy;
        var desde = filtros.Desde ?? (hasta.DayNumber >= 29 ? hasta.AddDays(-29) : DateOnly.MinValue);
        if (desde > hasta) throw new ReporteInvalidoException("La fecha desde no puede ser posterior a hasta.");
        if (hasta == DateOnly.MaxValue || hasta.DayNumber - desde.DayNumber > 365)
            throw new ReporteInvalidoException("Seleccioná un rango de hasta 366 días y una fecha hasta anterior a 9999-12-31.");
        if (filtros.Estado.HasValue && !System.Enum.IsDefined(filtros.Estado.Value) || filtros.ProductoId is <= 0)
            throw new ReporteInvalidoException("El estado o producto del filtro no es válido.");
        return new(desde, hasta);
    }
    public static bool EsVenta(EstadoPedido estado) => estado is EstadoPedido.Confirmado or EstadoPedido.Entregado;
    public static void ValidarFormato(string formato)
    {
        if (formato is not ("csv" or "xlsx")) throw new ReporteInvalidoException("El formato debe ser csv o xlsx.");
    }
    public static void ValidarFilas(int cantidad)
    {
        if (cantidad > LimiteFilas) throw new ReporteInvalidoException("El reporte excede las 50000 filas. Reducí el rango de fechas o filtrá por producto.");
    }
    public static ResumenReporteDto Calcular(PeriodoReporte periodo, IReadOnlyList<PedidoReporteFila> filas, int stockBajo)
    {
        var pedidos = filas.GroupBy(f => f.PedidoId).ToArray();
        var ventas = filas.Where(f => EsVenta(f.Estado)).ToArray();
        var total = ventas.Sum(f => f.PrecioUnitario * f.Cantidad);
        var cantidadVentas = ventas.Select(f => f.PedidoId).Distinct().Count();
        var estados = System.Enum.GetValues<EstadoPedido>().Select(estado => new EstadoReporteDto(estado.ToString(), pedidos.Count(g => g.First().Estado == estado), filas.Where(f => f.Estado == estado).Sum(f => f.PrecioUnitario * f.Cantidad))).ToArray();
        var top = ventas.GroupBy(f => f.ProductoId).Select(g => new ProductoVendidoDto(g.Key, g.First().Producto, g.Sum(f => (long)f.Cantidad), g.Sum(f => f.PrecioUnitario * f.Cantidad))).OrderByDescending(p => p.UnidadesVendidas).ThenBy(p => p.ProductoId).Take(5).ToArray();
        return new(periodo, total, cantidadVentas == 0 ? 0 : decimal.Round(total / cantidadVentas, 2), pedidos.Length,
            pedidos.Length == 0 ? 0 : decimal.Round(100m * pedidos.Count(g => g.First().Estado == EstadoPedido.Cancelado) / pedidos.Length, 2), estados, top, stockBajo);
    }
}
