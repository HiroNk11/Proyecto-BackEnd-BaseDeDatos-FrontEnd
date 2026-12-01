export interface PaymentStatus {
  estadoPago: string;
  mode: "real" | "simulated";
  pagoId: string | null;
  monto: number;
  moneda: string;
  fechaAcreditacionUtc: string | null;
  metodoPago: string | null;
  requiereRevision: boolean;
}
export interface PaymentPreference {
  preferenceId: string;
  initPoint: string;
  sandboxInitPoint: string | null;
  mode: "real" | "simulated";
}
