import type { Pedido } from "../models/Pedido";
import type { PaymentStatus } from "../models/Pago";

type Cell = string | number;
export function csv(rows: Cell[][]): Uint8Array {
  const safe = (value: Cell) => {
    const text =
      typeof value === "number"
        ? String(value)
        : ["=", "+", "@", "-"].includes(value.trimStart().charAt(0)) ||
            value.charCodeAt(0) < 32
          ? "'" + value
          : value;
    return '"' + text.replace(/"/g, '""') + '"';
  };
  return new TextEncoder().encode(
    "\ufeff" + rows.map((row) => row.map(safe).join(",")).join("\r\n") + "\r\n",
  );
}
const xml = (s: string) =>
  s
    .split("")
    .filter(
      (c) => c.charCodeAt(0) >= 32 || [9, 10, 13].includes(c.charCodeAt(0)),
    )
    .join("")
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;");
/** Small uncompressed ZIP writer, solely for the showcase SpreadsheetML export. */
function zip(files: Record<string, string>): Uint8Array {
  const encoder = new TextEncoder(),
    chunks: Uint8Array[] = [],
    central: Uint8Array[] = [];
  let offset = 0;
  const crc = (bytes: Uint8Array) => {
    let n = 0xffffffff;
    for (const b of bytes) {
      n ^= b;
      for (let j = 0; j < 8; j++) n = (n >>> 1) ^ (n & 1 ? 0xedb88320 : 0);
    }
    return (n ^ 0xffffffff) >>> 0;
  };
  for (const [filename, content] of Object.entries(files)) {
    const name = encoder.encode(filename),
      data = encoder.encode(content),
      checksum = crc(data);
    const local = new Uint8Array(30 + name.length),
      l = new DataView(local.buffer);
    l.setUint32(0, 0x04034b50, true);
    l.setUint16(4, 20, true);
    l.setUint16(10, 0, true);
    l.setUint16(12, 33, true);
    l.setUint32(14, checksum, true);
    l.setUint32(18, data.length, true);
    l.setUint32(22, data.length, true);
    l.setUint16(26, name.length, true);
    local.set(name, 30);
    chunks.push(local, data);
    const directory = new Uint8Array(46 + name.length),
      d = new DataView(directory.buffer);
    d.setUint32(0, 0x02014b50, true);
    d.setUint16(4, 20, true);
    d.setUint16(6, 20, true);
    d.setUint16(14, 33, true);
    d.setUint32(16, checksum, true);
    d.setUint32(20, data.length, true);
    d.setUint32(24, data.length, true);
    d.setUint16(28, name.length, true);
    d.setUint32(42, offset, true);
    directory.set(name, 46);
    central.push(directory);
    offset += local.length + data.length;
  }
  const centralSize = central.reduce((sum, b) => sum + b.length, 0),
    end = new Uint8Array(22),
    e = new DataView(end.buffer);
  e.setUint32(0, 0x06054b50, true);
  e.setUint16(8, central.length, true);
  e.setUint16(10, central.length, true);
  e.setUint32(12, centralSize, true);
  e.setUint32(16, offset, true);
  const result = new Uint8Array(offset + centralSize + end.length);
  let cursor = 0;
  for (const chunk of [...chunks, ...central, end]) {
    result.set(chunk, cursor);
    cursor += chunk.length;
  }
  return result;
}
export function xlsx(rows: Cell[][]): Uint8Array {
  const column = (index: number) => {
    let result = "";
    for (let i = index + 1; i > 0; i = Math.floor((i - 1) / 26))
      result = String.fromCharCode(65 + ((i - 1) % 26)) + result;
    return result;
  };
  const sheet = rows
    .map(
      (row, i) =>
        `<row r="${i + 1}">${row.map((cell, j) => (typeof cell === "number" ? `<c r="${column(j)}${i + 1}"><v>${Number.isFinite(cell) ? cell : 0}</v></c>` : `<c r="${column(j)}${i + 1}" t="inlineStr"><is><t xml:space="preserve">${xml(cell)}</t></is></c>`)).join("")}</row>`,
    )
    .join("");
  const header = '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>';
  return zip({
    "[Content_Types].xml":
      header +
      '<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/></Types>',
    "_rels/.rels":
      header +
      '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>',
    "xl/workbook.xml":
      header +
      '<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="Reporte demo" sheetId="1" r:id="rId1"/></sheets></workbook>',
    "xl/_rels/workbook.xml.rels":
      header +
      '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/></Relationships>',
    "xl/worksheets/sheet1.xml":
      header +
      `<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetViews><sheetView workbookViewId="0"><pane ySplit="1" topLeftCell="A2" activePane="bottomLeft" state="frozen"/></sheetView></sheetViews><sheetData>${sheet}</sheetData><autoFilter ref="A1:${column(Math.max(0, rows[0].length - 1))}${Math.max(1, rows.length)}"/></worksheet>`,
  });
}
/** Valid PDF 1.4 with byte-correct xref, WinAnsi text and paginated Courier rows. */
export function receipt(order: Pedido, payment: PaymentStatus): Uint8Array {
  const money = (n: number) =>
    n.toLocaleString("es-AR", {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2,
    });
  const lines = [
    `Pedido: ${String(order.id).padStart(8, "0")}    Estado: ${order.estado}`,
    `Cliente: ${order.nombreCliente}`,
    `Fecha UTC: ${order.fecha}`,
    `Pago: ${payment.estadoPago} (SIMULADO)`,
    `Referencia: ${payment.pagoId || "Pendiente de pago"}`,
    "",
    ...order.detalles.flatMap((d) => [
      d.nombreProducto,
      `  ${d.cantidad} x ARS ${money(d.precioUnitario)} = ARS ${money(d.subtotal)}`,
    ]),
    "",
    `TOTAL ARS ${money(order.total)}`,
    "",
    "Datos ficticios. No representa un cobro ni una factura fiscal.",
    "No emitido por Mercado Pago ni autorizado por ARCA.",
  ];
  const wrapped = lines.flatMap((line) => {
    const result: string[] = [];
    for (let i = 0; i < Math.max(1, line.length); i += 82)
      result.push(line.slice(i, i + 82));
    return result;
  });
  const pages: string[][] = [];
  for (let i = 0; i < wrapped.length; i += 44)
    pages.push(wrapped.slice(i, i + 44));
  const escaped = (value: string) =>
    [...value]
      .map((c) => {
        let n = c.charCodeAt(0);
        if (n === 0x2013 || n === 0x2014) n = 45;
        if (n > 255 || n < 32) n = 63;
        return n > 126
          ? "\\" + n.toString(8).padStart(3, "0")
          : "()\\".includes(String.fromCharCode(n))
            ? "\\" + String.fromCharCode(n)
            : String.fromCharCode(n);
      })
      .join("");
  const objects: string[] = [
    "<< /Type /Catalog /Pages 2 0 R >>",
    "",
    "<< /Type /Font /Subtype /Type1 /BaseFont /Courier /Encoding /WinAnsiEncoding >>",
  ];
  const pageIds: number[] = [];
  for (let index = 0; index < pages.length; index++) {
    const pageId = objects.length + 1,
      streamId = pageId + 1;
    pageIds.push(pageId);
    const text = (size: number, x: number, y: number, value: string) =>
      `BT /F1 ${size} Tf ${x} ${y} Td (${escaped(value)}) Tj ET\n`;
    const stream =
      text(17, 40, 795, "ComercioPedidos") +
      text(11, 40, 771, "COMPROBANTE DEMO - NO FISCAL") +
      "0.4 G 40 755 m 555 755 l S\n0 g\n" +
      pages[index]
        .map((line, i) => text(9.5, 40, 730 - i * 14, line))
        .join("") +
      text(
        9,
        40,
        40,
        `Simulación local | Página ${index + 1} de ${pages.length}`,
      );
    objects.push(
      `<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R >> >> /Contents ${streamId} 0 R >>`,
      `<< /Length ${stream.length} >>\nstream\n${stream}endstream`,
    );
  }
  objects[1] = `<< /Type /Pages /Kids [${pageIds.map((id) => `${id} 0 R`).join(" ")}] /Count ${pages.length} >>`;
  let pdf = "%PDF-1.4\n",
    offsets = [0];
  objects.forEach((object, i) => {
    offsets.push(pdf.length);
    pdf += `${i + 1} 0 obj\n${object}\nendobj\n`;
  });
  const xref = pdf.length;
  pdf +=
    `xref\n0 ${objects.length + 1}\n0000000000 65535 f \n` +
    offsets
      .slice(1)
      .map((offset) => `${String(offset).padStart(10, "0")} 00000 n \n`)
      .join("") +
    `trailer\n<< /Size ${objects.length + 1} /Root 1 0 R >>\nstartxref\n${xref}\n%%EOF\n`;
  return new TextEncoder().encode(pdf);
}
