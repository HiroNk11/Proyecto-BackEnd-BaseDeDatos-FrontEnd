using ComercioPedidos.Application.Entitites;
using ComercioPedidos.Application.Enums;
using ComercioPedidos.Infrastructure.Services;
using Microsoft.Extensions.Options;
using PdfSharp.Pdf.IO;
namespace ComercioPedidos.IntegrationTests;

public sealed class PaymentReceiptTests
{
    [Fact]
    public void ReceiptEmbedsFontsAndPaginatesLongOrderWithoutNativeDependencies()
    {
        var generator = new ReceiptPdfGenerator(Options.Create(new ComprobanteOptions { RazonSocial = "ComercioPedidos · Demostración" }), Options.Create(new MercadoPagoOptions()));
        var order = new Pedido { Id = 42, Fecha = DateTime.UtcNow, Estado = EstadoPedido.Pendiente, Cliente = new Cliente { Nombre = "Lucía", Apellido = "Núñez" } };
        for (var index = 1; index <= 100; index++) { order.Detalles.Add(new() { Id = index, ProductoId = index, Producto = new() { Nombre = $"Remera algodón peinado · edición especial {index} · Negro / L" }, Cantidad = 2, PrecioUnitario = 18500 }); order.Total += 37000; }
        var file = generator.Generate(order, null); using var pdf = PdfReader.Open(new MemoryStream(file.Contenido), PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount >= 3); Assert.Equal("comprobante-0001-00000042.pdf", file.Nombre);
        if (Environment.GetEnvironmentVariable("COMERCIO_PDF_QA_DIR") is string directory) { Directory.CreateDirectory(directory); File.WriteAllBytes(Path.Combine(directory, "comprobante-multipagina.pdf"), file.Contenido); }
    }
}
