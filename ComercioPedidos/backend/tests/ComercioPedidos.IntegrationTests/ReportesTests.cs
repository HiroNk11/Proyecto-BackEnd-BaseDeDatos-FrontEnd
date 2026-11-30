using System.IO.Compression;
using System.Net.Http.Json;
using System.Text;
using System.Xml.Linq;
using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Entitites;
using ComercioPedidos.Application.Enum;
using ComercioPedidos.Application.Enums;
using ComercioPedidos.Infrastructure.Data;
using ComercioPedidos.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ComercioPedidos.IntegrationTests;

public sealed class ReportesTests
{
    private const string Period = "desde=2026-11-29&hasta=2026-11-29";
    private static async Task<int> Seed(ApiFactory factory)
    {
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>();
        var client = new Cliente { Nombre = "Lucía", Apellido = "Demo", Email = "demo@example.com", Activo = true }; var first = new Producto { Nombre = "Remera ñ", Precio = 9999, Stock = 8, StockMinimo = 8, Activo = true }; var second = new Producto { Nombre = "Buzo", Precio = 9999, Stock = 8, StockMinimo = 2, Activo = true }; db.AddRange(client, first, second, new Producto { Nombre = "Inactivo", Precio = 1, Stock = 0, StockMinimo = 1, Activo = false }); await db.SaveChangesAsync();
        Pedido Order(EstadoPedido state, DateTime? date = null) => new() { ClienteId = client.Id, Fecha = date ?? new(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc), Estado = state };
        void Line(Pedido order, Producto product, int quantity, decimal price) { order.Detalles.Add(new() { ProductoId = product.Id, Cantidad = quantity, PrecioUnitario = price }); order.Total += quantity * price; }
        var confirmed = Order(EstadoPedido.Confirmado); Line(confirmed, first, 2, 10); Line(confirmed, second, 1, 20);
        var delivered = Order(EstadoPedido.Entregado); Line(delivered, first, 3, 10);
        var cancelled = Order(EstadoPedido.Cancelado); Line(cancelled, first, 4, 10);
        var pending = Order(EstadoPedido.Pendiente); Line(pending, second, 2, 20);
        var preparing = Order(EstadoPedido.EnPreparacion); Line(preparing, first, 1, 10);
        var shipped = Order(EstadoPedido.Enviado); Line(shipped, second, 1, 20);
        var old = Order(EstadoPedido.Confirmado, new(2025, 1, 1)); Line(old, first, 100, 1);
        db.AddRange(confirmed, delivered, cancelled, pending, preparing, shipped, old); await db.SaveChangesAsync();
        db.MovimientosStock.AddRange(
            new() { ProductoId = first.Id, Fecha = new(2026, 11, 20), Tipo = TipoMovimientoStock.Entrada, TipoMovimiento = ClaseMovimientoStock.Ingreso, Cantidad = 10, StockAnterior = 0, StockPosterior = 10, Motivo = "Inicial", UsuarioId = "operador" },
            new() { ProductoId = first.Id, Fecha = new(2026, 11, 29, 13, 0, 0), Tipo = TipoMovimientoStock.Salida, TipoMovimiento = ClaseMovimientoStock.ReservaPorPedido, Cantidad = 4, StockAnterior = 10, StockPosterior = 6, PedidoId = confirmed.Id, Motivo = "=HYPERLINK(\"test\")\nControl, ñ", UsuarioId = "@operador" },
            new() { ProductoId = first.Id, Fecha = new(2026, 12, 1), Tipo = TipoMovimientoStock.Entrada, TipoMovimiento = ClaseMovimientoStock.Ingreso, Cantidad = 2, StockAnterior = 6, StockPosterior = 8, Motivo = "Posterior", UsuarioId = "operador" });
        await db.SaveChangesAsync(); return first.Id;
    }
    [Fact]
    public async Task SummaryUsesRealSnapshotsInclusiveUtcDatesAndAuditedTurnover()
    {
        using var factory = new ApiFactory(); using var client = factory.Client("Operador"); await Seed(factory); var summary = await client.GetFromJsonAsync<ResumenReporteDto>($"/api/reportes/resumen?{Period}"); Assert.Equal(70, summary!.TotalFacturado); Assert.Equal(35, summary.TicketPromedio); Assert.Equal(6, summary.CantidadPedidos); Assert.Equal(16.67m, summary.TasaCancelacion); Assert.Equal(1, summary.ItemsStockBajo); Assert.Equal(8, summary.TopProductos[0].StockPromedio); Assert.Equal(.625m, summary.TopProductos[0].RotacionStock); Assert.Null(summary.TopProductos[1].RotacionStock);
        var filtered = await client.GetFromJsonAsync<ResumenReporteDto>($"/api/reportes/resumen?{Period}&productoId={summary.TopProductos[0].ProductoId}&estado=Confirmado"); Assert.Equal(20, filtered!.TotalFacturado); Assert.Equal(20, filtered.TicketPromedio); Assert.Equal(1, filtered.CantidadPedidos);
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>(); Assert.Equal(7, await db.Pedidos.CountAsync()); Assert.Equal(3, await db.MovimientosStock.CountAsync()); Assert.Equal(8, (await db.Productos.FindAsync(summary.TopProductos[0].ProductoId))!.Stock);
    }
    [Theory]
    [InlineData("resumen")]
    [InlineData("pedidos/exportar")]
    [InlineData("movimientos-stock/exportar")]
    public async Task ReportEndpointsRejectCustomersAndAnonymous(string route)
    {
        using var factory = new ApiFactory(); using var customer = factory.Client("Cliente", "1"); using var anonymous = factory.Client(null); Assert.Equal(403, (int)(await customer.GetAsync($"/api/reportes/{route}")).StatusCode); Assert.Equal(401, (int)(await anonymous.GetAsync($"/api/reportes/{route}")).StatusCode);
    }
    [Theory]
    [InlineData("desde=2026-11-30&hasta=2026-11-29")]
    [InlineData("desde=oops")]
    [InlineData("hasta=2026-02-30")]
    [InlineData("productoId=0")]
    [InlineData("estado=Desconocido")]
    [InlineData("estado=999")]
    [InlineData("desde=2020-01-01&hasta=2026-11-30")]
    public async Task InvalidFiltersReturnProblemDetails400(string query)
    {
        using var factory = new ApiFactory(); using var client = factory.Client(); foreach (var route in new[] { "resumen", "pedidos/exportar", "movimientos-stock/exportar" }) { using var response = await client.GetAsync($"/api/reportes/{route}?{query}"); Assert.Equal(400, (int)response.StatusCode); Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType); }
    }
    [Theory]
    [InlineData("pedidos", "csv")]
    [InlineData("pedidos", "xlsx")]
    [InlineData("movimientos-stock", "csv")]
    [InlineData("movimientos-stock", "xlsx")]
    public async Task ExportsHaveValidEncodingPackageTypesAuditAndNoFormulaExecution(string type, string format)
    {
        using var factory = new ApiFactory(); using var client = factory.Client("Operador"); await Seed(factory); using var response = await client.GetAsync($"/api/reportes/{type}/exportar?{Period}&formato={format}"); Assert.Equal(200, (int)response.StatusCode); Assert.True(response.Headers.CacheControl!.NoStore); Assert.Contains($"{type}-20261129-20261129.{format}", response.Content.Headers.ContentDisposition!.ToString()); var bytes = await response.Content.ReadAsByteArrayAsync();
        if (format == "csv")
        {
            Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType); Assert.Equal(new byte[] { 239, 187, 191 }, bytes.Take(3)); var text = Encoding.UTF8.GetString(bytes); Assert.Contains("Fecha UTC", text); Assert.Contains("2026-11-29T", text); Assert.Contains("Remera ñ", text); Assert.DoesNotContain("2025-01-01", text);
            using var parser = new Microsoft.VisualBasic.FileIO.TextFieldParser(new StringReader(text.TrimStart('\uFEFF'))) { HasFieldsEnclosedInQuotes = true }; parser.SetDelimiters(","); var parsedRows = new List<string[]>(); while (!parser.EndOfData) parsedRows.Add(parser.ReadFields()!); Assert.All(parsedRows, row => Assert.Equal(type == "pedidos" ? 10 : 11, row.Length)); Assert.Equal(type == "pedidos" ? 8 : 2, parsedRows.Count);
            if (type == "movimientos-stock") { Assert.Contains("Responsable", text); Assert.Contains("Stock anterior", text); Assert.Contains("Stock nuevo", text); Assert.Contains("'@operador", text); Assert.Contains("'=HYPERLINK", text); Assert.Contains("\"\"test\"\"", text); }
        }
        else
        {
            Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", response.Content.Headers.ContentType!.MediaType); using var zip = new ZipArchive(new MemoryStream(bytes)); foreach (var name in new[] { "[Content_Types].xml", "_rels/.rels", "xl/workbook.xml", "xl/_rels/workbook.xml.rels", "xl/worksheets/sheet1.xml" }) Assert.NotNull(zip.GetEntry(name)); using var stream = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open(); var xml = XDocument.Load(stream); XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main"; Assert.Equal(ns + "worksheet", xml.Root!.Name); Assert.All(xml.Descendants(), e => Assert.Equal(ns, e.Name.Namespace)); Assert.Empty(xml.Descendants(ns + "f")); Assert.Contains(xml.Descendants(ns + "c"), c => (string?)c.Attribute("t") == "n"); Assert.Contains(xml.Descendants(ns + "t"), t => t.Value == "Fecha UTC"); Assert.Equal(type == "pedidos" ? 8 : 2, xml.Descendants(ns + "row").Count());
        }
    }
    [Fact]
    public async Task EmptyExportsAreValidAndUnknownFormatIsRejected()
    {
        using var factory = new ApiFactory(); using var client = factory.Client(); var summary = await client.GetFromJsonAsync<ResumenReporteDto>($"/api/reportes/resumen?{Period}"); Assert.Equal(0, summary!.CantidadPedidos); foreach (var type in new[] { "pedidos", "movimientos-stock" }) { using var empty = await client.GetAsync($"/api/reportes/{type}/exportar?{Period}"); Assert.Equal(200, (int)empty.StatusCode); Assert.Contains("Fecha UTC", await empty.Content.ReadAsStringAsync()); Assert.Equal(400, (int)(await client.GetAsync($"/api/reportes/{type}/exportar?{Period}&formato=pdf")).StatusCode); }
    }
    [Fact]
    public async Task StateFilterExcludesUnlinkedInventoryMovements()
    {
        using var factory = new ApiFactory(); using var client = factory.Client(); await Seed(factory); var csv = await client.GetStringAsync($"/api/reportes/movimientos-stock/exportar?desde=2026-11-01&hasta=2026-12-01&estado=Confirmado"); Assert.Contains("ReservaPorPedido", csv); Assert.DoesNotContain("Inicial", csv); Assert.DoesNotContain("Posterior", csv);
    }
    [Theory]
    [InlineData("=SUM(A1:A2)")]
    [InlineData("  +cmd")]
    [InlineData("\t@cmd")]
    [InlineData("-cmd")]
    public void CsvSanitizesTextCellsAndPreservesActualNumbers(string input)
    {
        var file = ReportFileWriter.Create("test", "csv", new(new(2026, 11, 29), new(2026, 11, 29)), ["Texto", "Número"], new IReadOnlyList<object?>[] { new object?[] { input, -12.5m } }); var text = Encoding.UTF8.GetString(file.Contenido); Assert.Contains("\"'" + input + "\"", text); Assert.Contains("\"-12.5\"", text);
    }
}
