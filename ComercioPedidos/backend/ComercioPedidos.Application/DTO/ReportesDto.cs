using System.ComponentModel.DataAnnotations;
using ComercioPedidos.Application.Enums;

namespace ComercioPedidos.Application.DTO;

public sealed class ReporteFiltroDto
{
    public DateOnly? Desde { get; set; }
    public DateOnly? Hasta { get; set; }
    [EnumDataType(typeof(EstadoPedido))] public EstadoPedido? Estado { get; set; }
    [Range(1, int.MaxValue)] public int? ProductoId { get; set; }
}
public sealed record PeriodoReporte(DateOnly Desde, DateOnly Hasta);
public sealed record PedidoReporteFila(int PedidoId, DateTime FechaUtc, int ClienteId, string Cliente, EstadoPedido Estado, int ProductoId, string Producto, int Cantidad, decimal PrecioUnitario);
public sealed record EstadoReporteDto(string Estado, int Cantidad, decimal Importe);
public sealed record ProductoVendidoDto(int ProductoId, string Nombre, long UnidadesVendidas, decimal Importe, decimal? StockPromedio = null, decimal? RotacionStock = null);
public sealed record ResumenReporteDto(PeriodoReporte Periodo, decimal TotalFacturado, decimal TicketPromedio, int CantidadPedidos, decimal TasaCancelacion, IReadOnlyList<EstadoReporteDto> PedidosPorEstado, IReadOnlyList<ProductoVendidoDto> TopProductos, int ItemsStockBajo);
public sealed record ArchivoReporteDto(byte[] Contenido, string ContentType, string Nombre);
