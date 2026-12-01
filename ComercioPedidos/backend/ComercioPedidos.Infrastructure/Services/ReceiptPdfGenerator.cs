using System.Globalization;
using System.Reflection;
using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Entitites;
using Microsoft.Extensions.Options;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace ComercioPedidos.Infrastructure.Services;

public sealed class ComprobanteOptions
{
    public string RazonSocial { get; set; } = "ComercioPedidos";
    public string Cuit { get; set; } = "";
    public string PuntoVenta { get; set; } = "0001";
    public bool IsValid() => !string.IsNullOrWhiteSpace(RazonSocial) && RazonSocial.Length <= 160 && Cuit.Length <= 20 && Cuit.All(c => char.IsAsciiDigit(c) || c == '-') && PuntoVenta.Length is >= 1 and <= 5 && PuntoVenta.All(char.IsAsciiDigit);
}
public sealed class ReceiptPdfGenerator(IOptions<ComprobanteOptions> options, IOptions<MercadoPagoOptions> mercadoPago)
{
    private sealed class EmbeddedFonts : IFontResolver
    {
        public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic) => new(bold ? "NotoSans-Bold" : "NotoSans-Regular");
        public byte[] GetFont(string faceName) { using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"ComercioPedidos.Infrastructure.Assets.Fonts.{faceName}.ttf") ?? throw new InvalidOperationException("Missing embedded receipt font."); using var data = new MemoryStream(); stream.CopyTo(data); return data.ToArray(); }
    }
    private static readonly Lazy<bool> Fonts = new(() => { GlobalFontSettings.FontResolver = new EmbeddedFonts(); return true; });
    public ArchivoComprobante Generate(Pedido order, PagoPedido? payment)
    {
        _ = Fonts.Value; var config = options.Value; var culture = CultureInfo.GetCultureInfo("es-AR");
        var number = $"{config.PuntoVenta.PadLeft(4, '0')}-{order.Id:D8}";
        using var document = new PdfDocument(); document.Info.Title = $"Comprobante de pedido {number}"; document.Info.Author = config.RazonSocial;
        var regular = new XFont("Noto Sans", 10, XFontStyleEx.Regular, new XPdfFontOptions(PdfFontEncoding.Unicode)); var bold = new XFont("Noto Sans", 10, XFontStyleEx.Bold, new XPdfFontOptions(PdfFontEncoding.Unicode)); var small = new XFont("Noto Sans", 8, XFontStyleEx.Regular, new XPdfFontOptions(PdfFontEncoding.Unicode)); var title = new XFont("Noto Sans", 19, XFontStyleEx.Bold, new XPdfFontOptions(PdfFontEncoding.Unicode));
        var ink = new XSolidBrush(XColor.FromArgb(22, 48, 66)); var accent = new XSolidBrush(XColor.FromArgb(21, 94, 117));
        XGraphics? graphics = null; double y = 0; bool tableActive = false;
        void TableHeader() { graphics!.DrawRectangle(new XSolidBrush(XColor.FromArgb(237, 243, 247)), 44, y, 507, 27); graphics.DrawString("Producto", bold, ink, new XPoint(51, y + 18)); graphics.DrawString("Cant.", bold, ink, new XPoint(314, y + 18)); graphics.DrawString("Precio unit.", bold, ink, new XPoint(365, y + 18)); graphics.DrawString("Subtotal", bold, ink, new XPoint(475, y + 18)); y += 35; }
        void Page() { graphics?.Dispose(); var page = document.AddPage(); page.Size = PdfSharp.PageSize.A4; graphics = XGraphics.FromPdfPage(page); y = 42; graphics.DrawString("COMPROBANTE DE PEDIDO / PAGO", bold, accent, new XPoint(44, y + 12)); y += 30; if (tableActive) TableHeader(); }
        void Ensure(double height) { if (graphics is null || y + height > 755) Page(); }
        List<string> Wrap(string value, XFont font, double width)
        {
            var lines = new List<string>(); var line = "";
            foreach (var word in value.Replace('\r', ' ').Replace('\n', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var next = line.Length == 0 ? word : line + " " + word;
                if (graphics!.MeasureString(next, font).Width <= width) { line = next; continue; }
                if (line.Length > 0) { lines.Add(line); line = ""; }
                foreach (var character in word) { var chunk = line + character; if (graphics.MeasureString(chunk, font).Width > width && line.Length > 0) { lines.Add(line); line = character.ToString(); } else line = chunk; }
            }
            if (line.Length > 0) lines.Add(line); return lines.Count > 0 ? lines : [""];
        }
        void Text(string value, XFont? font = null) { font ??= regular; var lineHeight = Math.Max(17, font.Size * 1.45); foreach (var line in Wrap(value, font, 507)) { Ensure(lineHeight); graphics!.DrawString(line, font, ink, new XPoint(44, y + font.Size + 1)); y += lineHeight; } }
        Page(); Text(config.RazonSocial, title); y += 8; Text($"CUIT: {(string.IsNullOrWhiteSpace(config.Cuit) ? "No configurado" : config.Cuit)}"); Text($"Comprobante: {number}", bold); Text($"Fecha del pedido: {order.Fecha:dd/MM/yyyy HH:mm} UTC"); Text($"Cliente: {order.Cliente?.Nombre} {order.Cliente?.Apellido}"); Text($"Pedido #{order.Id} - Estado: {order.Estado}");
        if (payment?.Simulado ?? mercadoPago.Value.Simulated) Text("DEMO / PAGO SIMULADO - No acredita un pago real", bold);
        y += 15;
        Ensure(35); tableActive = true; TableHeader();
        foreach (var detail in order.Detalles.OrderBy(d => d.Id))
        {
            var lines = Wrap(detail.Producto?.Nombre ?? $"Producto {detail.ProductoId}", regular, 249); var height = lines.Count * 16 + 14; Ensure(height);
            for (var i = 0; i < lines.Count; i++) graphics!.DrawString(lines[i], regular, ink, new XPoint(51, y + 12 + i * 16));
            graphics!.DrawString(detail.Cantidad.ToString(culture), regular, ink, new XRect(306, y, 40, 18), XStringFormats.TopRight);
            graphics.DrawString(detail.PrecioUnitario.ToString("N2", culture), regular, ink, new XRect(350, y, 89, 18), XStringFormats.TopRight);
            graphics.DrawString((detail.Cantidad * detail.PrecioUnitario).ToString("N2", culture), regular, ink, new XRect(443, y, 101, 18), XStringFormats.TopRight);
            y += height; graphics.DrawLine(new XPen(XColor.FromArgb(220, 228, 237)), 44, y - 4, 551, y - 4);
        }
        tableActive = false; y += 12; Ensure(110); Text($"TOTAL ARS {order.Total.ToString("N2", culture)}", title); y += 12;
        Text($"Estado del pago: {payment?.EstadoPago ?? "Pendiente"}", bold);
        if (payment?.FechaAcreditacionUtc is DateTime date) { Text($"Pago: {payment.PagoId} - Medio: {payment.MetodoPago}"); Text($"Acreditación: {date:dd/MM/yyyy HH:mm:ss} UTC"); }
        else Text("Pendiente de pago");
        if (payment?.RequiereRevision == true) Text("Requiere revisión del operador: verificar conciliación, cancelación o reintegro.", bold);
        graphics!.Dispose(); graphics = null;
        for (var index = 0; index < document.PageCount; index++) { using var footer = XGraphics.FromPdfPage(document.Pages[index], XGraphicsPdfPageOptions.Append); footer.DrawLine(new XPen(XColor.FromArgb(220, 228, 237)), 44, 781, 551, 781); footer.DrawString("Documento comercial no fiscal. No sustituye una factura.", small, ink, new XPoint(44, 800)); footer.DrawString($"Página {index + 1} / {document.PageCount}", small, ink, new XRect(442, 790, 109, 20), XStringFormats.CenterRight); }
        using var output = new MemoryStream(); document.Save(output, false); return new(output.ToArray(), $"comprobante-{number}.pdf");
    }
}
