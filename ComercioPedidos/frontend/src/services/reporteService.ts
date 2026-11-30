import http, { API_BASE_URL } from "./http";
import type {
  ReporteFiltros,
  ReporteFormato,
  ReporteTipo,
  ResumenReporte,
} from "../models/Reporte";
import { reportFilename, reportParams } from "../lib/reports";
const base = `${API_BASE_URL}/reportes`;
export async function obtenerResumen(
  filtros: ReporteFiltros,
): Promise<ResumenReporte> {
  return (
    await http.get<ResumenReporte>(`${base}/resumen`, {
      params: reportParams(filtros),
    })
  ).data;
}
export async function descargarReporte(
  tipo: ReporteTipo,
  formato: ReporteFormato,
  filtros: ReporteFiltros,
): Promise<{ blob: Blob; nombre: string }> {
  const params = reportParams(filtros);
  params.set("formato", formato);
  const response = await http.get<Blob>(`${base}/${tipo}/exportar`, {
    params,
    responseType: "blob",
    timeout: 60000,
  });
  const mime =
    formato === "csv"
      ? "text/csv"
      : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
  if (
    !(response.data instanceof Blob) ||
    !response.data.size ||
    !String(response.headers["content-type"]).startsWith(mime)
  )
    throw new Error("La API no devolvió un archivo de reporte válido.");
  return {
    blob: response.data,
    nombre: reportFilename(
      response.headers["content-disposition"],
      `${tipo}.${formato}`,
    ),
  };
}
