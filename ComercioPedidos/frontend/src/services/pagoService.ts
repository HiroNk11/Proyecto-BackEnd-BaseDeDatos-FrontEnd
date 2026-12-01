import http, { API_BASE_URL } from "./http";
import type { PaymentPreference, PaymentStatus } from "../models/Pago";
import { validatePdf } from "../lib/payments";
export async function obtenerPago(id: number): Promise<PaymentStatus> {
  return (await http.get<PaymentStatus>(`${API_BASE_URL}/pedidos/${id}/pago`))
    .data;
}
export async function crearPreferencia(id: number): Promise<PaymentPreference> {
  return (
    await http.post<PaymentPreference>(
      `${API_BASE_URL}/pedidos/${id}/preferencia-pago`,
      undefined,
      { timeout: 35000 },
    )
  ).data;
}
export async function simularPago(id: number): Promise<PaymentStatus> {
  return (
    await http.post<PaymentStatus>(`${API_BASE_URL}/pedidos/${id}/simular-pago`)
  ).data;
}
export async function descargarComprobante(id: number): Promise<Blob> {
  const response = await http.get<Blob>(
    `${API_BASE_URL}/pedidos/${id}/comprobante`,
    { responseType: "blob" },
  );
  validatePdf(new Uint8Array(await response.data.arrayBuffer()));
  return response.data;
}
