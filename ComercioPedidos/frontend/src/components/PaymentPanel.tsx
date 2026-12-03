import { useEffect, useRef, useState } from "react";
import type { PaymentStatus } from "../models/Pago";
import {
  obtenerPago,
  crearPreferencia,
  simularPago,
  descargarComprobante,
} from "../services/pagoService";
import { paymentTone, validCheckoutUrl } from "../lib/payments";
import { errorMessage } from "../lib/problem";
export default function PaymentPanel({
  id,
  estado,
  disabled,
  onUpdated,
  onBusyChange,
}: {
  id: number;
  estado: string;
  disabled: boolean;
  onUpdated: () => Promise<void>;
  onBusyChange: (busy: boolean) => void;
}) {
  const [data, setData] = useState<PaymentStatus | null>(null);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState("");
  const [revision, setRevision] = useState(0);
  const lock = useRef(false);
  useEffect(() => {
    let active = true;
    obtenerPago(id)
      .then((value) => {
        if (active) setData(value);
      })
      .catch((failure) => {
        if (active) setError(errorMessage(failure));
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [id, estado, revision]);
  async function action(kind: "pay" | "simulate" | "pdf") {
    if (lock.current || disabled) return;
    lock.current = true;
    setBusy(kind);
    onBusyChange(true);
    setError("");
    setNotice("");
    try {
      if (kind === "pay") {
        const preference = await crearPreferencia(id);
        if (preference.mode === "simulated")
          setNotice(
            "Checkout de prueba preparado. Usá Simular acreditación webhook; no se realizará ningún cobro real.",
          );
        else {
          if (!validCheckoutUrl(preference.initPoint))
            throw new Error("La URL de Checkout Pro no es válida.");
          window.location.assign(preference.initPoint);
        }
      } else if (kind === "simulate") {
        await simularPago(id);
        setData(await obtenerPago(id));
        await onUpdated();
        setNotice(
          import.meta.env.VITE_SHOWCASE === "true"
            ? "Acreditación simulada en el navegador. No se realizó un cobro ni una verificación con Mercado Pago."
            : "Acreditación simulada verificada por firma y consulta al proveedor local.",
        );
      } else {
        const blob = await descargarComprobante(id);
        const url = URL.createObjectURL(blob);
        const anchor = document.createElement("a");
        anchor.href = url;
        anchor.download = `comprobante-pedido-${id}.pdf`;
        document.body.append(anchor);
        try {
          anchor.click();
        } finally {
          anchor.remove();
          window.setTimeout(() => URL.revokeObjectURL(url), 1000);
        }
      }
    } catch (failure) {
      setError(errorMessage(failure));
    } finally {
      lock.current = false;
      setBusy("");
      onBusyChange(false);
    }
  }
  return (
    <section className="payment-panel" aria-label="Pago y comprobante">
      <div className="list-caption">
        <h3>Pago y comprobante</h3>
        {data && (
          <span
            className={`payment-badge payment-${paymentTone(data.estadoPago)}`}
          >
            {data.estadoPago}
          </span>
        )}
      </div>
      {loading && <p role="status">Consultando pago…</p>}
      {error && (
        <div role="alert" className="error-message">
          <p>{error}</p>
          <button
            className="btn btn-secondary"
            disabled={!!busy || disabled}
            onClick={() => {
              setError("");
              setLoading(true);
              setRevision((v) => v + 1);
            }}
          >
            Actualizar pago
          </button>
        </div>
      )}
      {data?.mode === "simulated" && (
        <p className="reports-note">Modo simulado: no acredita dinero real.</p>
      )}
      {data?.requiereRevision && (
        <p role="status">
          El pago requiere revisión del operador antes de continuar.
        </p>
      )}
      {data?.pagoId && <p>Referencia de pago: {data.pagoId}</p>}
      <div className="payment-actions">
        {estado === "Pendiente" && data && (
          <>
            <button
              className="btn btn-primary"
              disabled={!!busy || disabled}
              onClick={() => void action("pay")}
            >
              {busy === "pay" && <span className="spinner" />}Pagar con Mercado
              Pago
            </button>
            {data.mode === "simulated" && (
              <button
                className="btn btn-secondary"
                disabled={!!busy || disabled}
                onClick={() => void action("simulate")}
              >
                {busy === "simulate" && <span className="spinner" />}Simular
                acreditación webhook
              </button>
            )}
          </>
        )}
        <button
          className="btn btn-secondary"
          disabled={!!busy || disabled}
          onClick={() => void action("pdf")}
        >
          {busy === "pdf" && <span className="spinner" />}Descargar comprobante
          (PDF)
        </button>
        <button
          className="btn btn-secondary"
          disabled={!!busy || disabled}
          onClick={() => {
            setLoading(true);
            setError("");
            setRevision((v) => v + 1);
            void onUpdated().catch((failure) =>
              setError(errorMessage(failure)),
            );
          }}
        >
          Consultar estado de pago
        </button>
      </div>
      {notice && <p role="status">{notice}</p>}
    </section>
  );
}
