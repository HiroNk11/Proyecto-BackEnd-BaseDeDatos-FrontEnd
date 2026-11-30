using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Enums;
using ComercioPedidos.Application.Exceptions;
using ComercioPedidos.Application.Rules;

namespace ComercioPedidos.UnitTests;

public sealed class ReporteRulesTests
{
    [Fact]
    public void RevenueUsesHistoricLinesAndDistinctOrders()
    {
        PedidoReporteFila[] rows = [Row(1, EstadoPedido.Confirmado, 1, 2, 10), Row(1, EstadoPedido.Confirmado, 2, 1, 20), Row(2, EstadoPedido.Entregado, 1, 3, 10), Row(3, EstadoPedido.Cancelado, 1, 4, 10), Row(4, EstadoPedido.Pendiente, 2, 2, 20), Row(5, EstadoPedido.EnPreparacion, 1, 1, 10), Row(6, EstadoPedido.Enviado, 2, 1, 20)];
        var summary = ReporteRules.Calcular(new(new(2026, 11, 29), new(2026, 11, 29)), rows, 2);
        Assert.Equal(70, summary.TotalFacturado); Assert.Equal(35, summary.TicketPromedio); Assert.Equal(6, summary.CantidadPedidos); Assert.Equal(16.67m, summary.TasaCancelacion); Assert.Equal(2, summary.ItemsStockBajo); Assert.All(summary.PedidosPorEstado, s => Assert.Equal(1, s.Cantidad)); Assert.Equal(5, summary.TopProductos[0].UnidadesVendidas); Assert.Equal(50, summary.TopProductos[0].Importe);
    }
    [Fact]
    public void EmptyReportHasZeroMetricsAndAllStates()
    {
        var summary = ReporteRules.Calcular(new(new(2026, 11, 29), new(2026, 11, 29)), [], 1); Assert.Equal(0, summary.TotalFacturado); Assert.Equal(0, summary.TicketPromedio); Assert.Equal(0, summary.TasaCancelacion); Assert.Equal(6, summary.PedidosPorEstado.Count); Assert.Empty(summary.TopProductos);
    }
    [Fact]
    public void TopProductsAreLimitedToFiveWithStableTieBreaks()
    {
        var rows = Enumerable.Range(1, 8).Select(i => Row(i, EstadoPedido.Confirmado, i, 1, 10)).Reverse().ToArray(); Assert.Equal(new[] { 1, 2, 3, 4, 5 }, ReporteRules.Calcular(new(new(2026, 11, 29), new(2026, 11, 29)), rows, 0).TopProductos.Select(p => p.ProductoId));
    }
    [Fact]
    public void DefaultPeriodIsThirtyUtcCalendarDates()
    {
        var result = ReporteRules.Periodo(new(), new(2026, 11, 30)); Assert.Equal(new DateOnly(2026, 11, 1), result.Desde); Assert.Equal(new DateOnly(2026, 11, 30), result.Hasta);
    }
    [Theory]
    [InlineData("2026-11-30", "2026-11-29")]
    [InlineData("2025-01-01", "2026-11-30")]
    [InlineData("9999-12-01", "9999-12-31")]
    public void InvalidDateRangesAreRejected(string from, string to) => Assert.Throws<ReporteInvalidoException>(() => ReporteRules.Periodo(new() { Desde = DateOnly.Parse(from), Hasta = DateOnly.Parse(to) }, new(2026, 11, 30)));
    [Theory][InlineData("pdf")][InlineData("CSV")][InlineData("")] public void UnknownFormatRejected(string format) => Assert.Throws<ReporteInvalidoException>(() => ReporteRules.ValidarFormato(format));
    [Fact] public void ReportLimitsDoNotSilentlyTruncate() => Assert.Throws<ReporteInvalidoException>(() => ReporteRules.ValidarFilas(50001));
    private static PedidoReporteFila Row(int id, EstadoPedido state, int product, int quantity, decimal price) => new(id, new(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc), 1, "Cliente", state, product, $"Producto {product}", quantity, price);
}
