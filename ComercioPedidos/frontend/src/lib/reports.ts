import type { ReporteFiltros } from "../models/Reporte";
export function reportRange(days: number, now = new Date()): ReporteFiltros {
  const until = new Date(now);
  until.setUTCHours(0, 0, 0, 0);
  const from = new Date(until);
  from.setUTCDate(from.getUTCDate() - days + 1);
  return {
    desde: from.toISOString().slice(0, 10),
    hasta: until.toISOString().slice(0, 10),
  };
}
export function reportFilterError(filter: ReporteFiltros): string {
  const validDate = (value: string) =>
    /^\d{4}-\d{2}-\d{2}$/.test(value) &&
    Number.isFinite(Date.parse(value)) &&
    new Date(value).toISOString().slice(0, 10) === value;
  if (!validDate(filter.desde) || !validDate(filter.hasta))
    return "Seleccioná fechas válidas.";
  if (filter.desde > filter.hasta)
    return "La fecha desde no puede ser posterior a hasta.";
  if (
    filter.hasta === "9999-12-31" ||
    (Date.parse(filter.hasta) - Date.parse(filter.desde)) / 86400000 > 365
  )
    return "El rango máximo es de 366 días.";
  return "";
}
export function reportParams(filter: ReporteFiltros): URLSearchParams {
  const params = new URLSearchParams({
    desde: filter.desde,
    hasta: filter.hasta,
  });
  if (filter.estado) params.set("estado", filter.estado);
  if (filter.productoId) params.set("productoId", String(filter.productoId));
  return params;
}
export function reportFilename(header: unknown, fallback: string): string {
  if (typeof header !== "string") return fallback;
  const name = /filename="?([a-zA-Z0-9_.-]+)"?(?:;|$)/.exec(header)?.[1];
  return name && !name.startsWith(".") ? name : fallback;
}
export function reportBar(value: number, maximum: number): number {
  return maximum > 0 ? Math.min(100, Math.max(0, (value / maximum) * 100)) : 0;
}
