using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Rules;

namespace ComercioPedidos.Infrastructure.Services;

// Small, dependency-free SpreadsheetML writer: text is always inlineStr, never a formula.
public static class ReportFileWriter
{
    private const string Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    public static ArchivoReporteDto Create(string tipo, string formato, PeriodoReporte periodo, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<object?>> rows)
    {
        ReporteRules.ValidarFormato(formato);
        var content = formato == "csv" ? Csv(headers, rows) : Xlsx(headers, rows);
        return new(content, formato == "csv" ? "text/csv; charset=utf-8" : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{tipo}-{periodo.Desde:yyyyMMdd}-{periodo.Hasta:yyyyMMdd}.{formato}");
    }
    private static bool IsNumber(object? value) => value is int or long or decimal;
    private static string Text(object? value) => value is IFormattable number ? number.ToString(null, CultureInfo.InvariantCulture) : value?.ToString() ?? "";
    private static string Clean(string value) => string.Concat(value.EnumerateRunes().Where(r => r.Value is 9 or 10 or 13 || r.Value is >= 0x20 and <= 0xD7FF || r.Value is >= 0xE000 and <= 0xFFFD || r.Value is >= 0x10000 and <= 0x10FFFF).Select(r => r.ToString()));
    private static string CsvCell(object? value)
    {
        var text = Clean(Text(value));
        var trimmed = text.TrimStart();
        if (!IsNumber(value) && (trimmed.Length > 0 && "=+-@".Contains(trimmed[0]) || text.Length > 0 && text[0] is '\t' or '\r' or '\n')) text = "'" + text;
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
    private static byte[] Csv(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<object?>> rows)
    {
        using var stream = new MemoryStream();
        using (var writer = new StreamWriter(stream, new UTF8Encoding(true), leaveOpen: true))
        {
            writer.NewLine = "\r\n";
            writer.WriteLine(string.Join(',', headers.Select(CsvCell)));
            foreach (var row in rows) writer.WriteLine(string.Join(',', row.Select(CsvCell)));
        }
        return stream.ToArray();
    }
    private static byte[] Xlsx(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<object?>> rows)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(zip, "[Content_Types].xml", """<?xml version="1.0" encoding="utf-8"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/></Types>""");
            Add(zip, "_rels/.rels", """<?xml version="1.0" encoding="utf-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>""");
            Add(zip, "xl/workbook.xml", """<?xml version="1.0" encoding="utf-8"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="Reporte" sheetId="1" r:id="rId1"/></sheets></workbook>""");
            Add(zip, "xl/_rels/workbook.xml.rels", """<?xml version="1.0" encoding="utf-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/></Relationships>""");
            using var entry = zip.CreateEntry("xl/worksheets/sheet1.xml", CompressionLevel.Fastest).Open();
            using var xml = XmlWriter.Create(entry, new XmlWriterSettings { Encoding = new UTF8Encoding(false), CloseOutput = false });
            xml.WriteStartDocument(); xml.WriteStartElement("worksheet", Spreadsheet);
            xml.WriteStartElement("sheetViews"); xml.WriteStartElement("sheetView"); xml.WriteAttributeString("workbookViewId", "0");
            xml.WriteStartElement("pane"); xml.WriteAttributeString("ySplit", "1"); xml.WriteAttributeString("topLeftCell", "A2"); xml.WriteAttributeString("activePane", "bottomLeft"); xml.WriteAttributeString("state", "frozen"); xml.WriteEndElement(); xml.WriteEndElement(); xml.WriteEndElement();
            xml.WriteStartElement("cols"); xml.WriteStartElement("col"); xml.WriteAttributeString("min", "1"); xml.WriteAttributeString("max", headers.Count.ToString(CultureInfo.InvariantCulture)); xml.WriteAttributeString("width", "26"); xml.WriteAttributeString("customWidth", "1"); xml.WriteEndElement(); xml.WriteEndElement();
            xml.WriteStartElement("sheetData");
            var rowNumber = 1;
            WriteRow(xml, rowNumber, headers.Cast<object?>().ToArray());
            foreach (var row in rows) WriteRow(xml, ++rowNumber, row);
            xml.WriteEndElement();
            xml.WriteStartElement("autoFilter"); xml.WriteAttributeString("ref", $"A1:{Column(headers.Count)}{rowNumber}"); xml.WriteEndElement();
            xml.WriteEndElement(); xml.WriteEndDocument();
        }
        return stream.ToArray();
    }
    private static void WriteRow(XmlWriter xml, int number, IReadOnlyList<object?> row)
    {
        xml.WriteStartElement("row"); xml.WriteAttributeString("r", number.ToString(CultureInfo.InvariantCulture));
        for (var index = 0; index < row.Count; index++)
        {
            var value = row[index];
            xml.WriteStartElement("c"); xml.WriteAttributeString("r", $"{Column(index + 1)}{number}"); xml.WriteAttributeString("t", IsNumber(value) ? "n" : "inlineStr");
            if (IsNumber(value)) xml.WriteElementString("v", Text(value));
            else { xml.WriteStartElement("is"); xml.WriteStartElement("t"); xml.WriteAttributeString("xml", "space", "http://www.w3.org/XML/1998/namespace", "preserve"); xml.WriteString(Clean(Text(value))); xml.WriteEndElement(); xml.WriteEndElement(); }
            xml.WriteEndElement();
        }
        xml.WriteEndElement();
    }
    private static string Column(int number)
    {
        var result = "";
        while (number > 0) { number--; result = (char)('A' + number % 26) + result; number /= 26; }
        return result;
    }
    private static void Add(ZipArchive zip, string name, string text)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false)); writer.Write(text);
    }
}
