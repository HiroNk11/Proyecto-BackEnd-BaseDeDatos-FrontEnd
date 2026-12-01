import { authorizedFetch } from "./authorizedFetch";
import { API_URL } from "../config/api";
import type { PaymentPreference, PaymentStatus } from "../models/Pago";
import { validatePdf } from "../lib/payments";
export async function obtenerPago(id: number): Promise<PaymentStatus> {
  return (
    await authorizedFetch(`${API_URL}/pedidos/${id}/pago`)
  ).json() as Promise<PaymentStatus>;
}
export async function crearPreferencia(id: number): Promise<PaymentPreference> {
  return (
    await authorizedFetch(
      `${API_URL}/pedidos/${id}/preferencia-pago`,
      { method: "POST" },
      35000,
    )
  ).json() as Promise<PaymentPreference>;
}
export async function simularPago(id: number): Promise<PaymentStatus> {
  return (
    await authorizedFetch(`${API_URL}/pedidos/${id}/simular-pago`, {
      method: "POST",
    })
  ).json() as Promise<PaymentStatus>;
}
export async function descargarComprobante(id: number): Promise<ArrayBuffer> {
  const response = await authorizedFetch(
    `${API_URL}/pedidos/${id}/comprobante`,
  );
  const bytes = await response.arrayBuffer();
  validatePdf(new Uint8Array(bytes));
  return bytes;
}
