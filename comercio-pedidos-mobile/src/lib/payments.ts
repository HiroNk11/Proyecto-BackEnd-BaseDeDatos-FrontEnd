export function paymentTone(status: string): string {
  return status === "Aprobado"
    ? "success"
    : status === "Rechazado" ||
        status === "Cancelado" ||
        status === "Reembolsado"
      ? "danger"
      : "pending";
}
export function validCheckoutUrl(value: string): boolean {
  try {
    const url = new URL(value);
    return (
      url.protocol === "https:" &&
      !url.username &&
      !url.password &&
      [
        "www.mercadopago.com.ar",
        "sandbox.mercadopago.com.ar",
        "www.mercadopago.com",
        "sandbox.mercadopago.com",
      ].includes(url.hostname)
    );
  } catch {
    return false;
  }
}
export function validatePdf(bytes: Uint8Array): void {
  if (bytes.length < 5 || String.fromCharCode(...bytes.slice(0, 5)) !== "%PDF-")
    throw new Error("La API no devolvió un comprobante PDF válido.");
}
