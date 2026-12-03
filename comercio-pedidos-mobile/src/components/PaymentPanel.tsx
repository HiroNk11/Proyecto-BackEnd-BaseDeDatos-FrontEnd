import { ui } from "@/constants/commerce";
import { useEffect, useRef, useState } from "react";
import {
  ActivityIndicator,
  Pressable,
  StyleSheet,
  Text,
  View,
} from "react-native";
import * as Linking from "expo-linking";
import type { PaymentStatus } from "../models/Pago";
import {
  obtenerPago,
  crearPreferencia,
  simularPago,
  descargarComprobante,
} from "../services/pagoService";
import { saveReceipt } from "../lib/receiptFile";
import { validCheckoutUrl, paymentTone } from "../lib/payments";
import { errorMessage } from "../lib/problem";
export default function PaymentPanel({
  id,
  estado,
  disabled,
  onBusyChange,
  onUpdated,
}: {
  id: number;
  estado: string;
  disabled: boolean;
  onBusyChange: (busy: boolean) => void;
  onUpdated: () => Promise<void>;
}) {
  const [data, setData] = useState<PaymentStatus | null>(null);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [busy, setBusy] = useState("");
  const [loading, setLoading] = useState(true);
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
        const pref = await crearPreferencia(id);
        if (pref.mode === "simulated")
          setNotice(
            "Checkout de prueba listo. Usá Simular acreditación; no hay cobro real.",
          );
        else {
          if (!validCheckoutUrl(pref.initPoint))
            throw new Error("La URL de Checkout Pro no es válida.");
          await Linking.openURL(pref.initPoint);
        }
      } else if (kind === "simulate") {
        await simularPago(id);
        setData(await obtenerPago(id));
        await onUpdated();
        setNotice("Acreditación simulada verificada.");
      } else
        await saveReceipt(
          await descargarComprobante(id),
          `comprobante-pedido-${id}.pdf`,
        );
    } catch (failure) {
      setError(errorMessage(failure));
    } finally {
      lock.current = false;
      setBusy("");
      onBusyChange(false);
    }
  }
  const blocked = !!busy || disabled;
  return (
    <View style={s.panel}>
      <Text style={s.title}>Pago y comprobante</Text>
      {loading && <ActivityIndicator />}
      {data && (
        <Text
          style={[
            s.badge,
            paymentTone(data.estadoPago) === "success"
              ? s.ok
              : paymentTone(data.estadoPago) === "danger"
                ? s.danger
                : s.pending,
          ]}
        >
          {data.estadoPago}
        </Text>
      )}
      {data?.mode === "simulated" && (
        <Text>Modo simulado: sin cobro real.</Text>
      )}
      {data?.requiereRevision && (
        <Text style={s.danger}>El pago requiere revisión del operador.</Text>
      )}
      {!!error && (
        <Text accessibilityRole="alert" style={s.danger}>
          {error}
        </Text>
      )}
      {!!notice && <Text accessibilityLiveRegion="polite">{notice}</Text>}
      {estado === "Pendiente" && data && (
        <>
          <Pressable
            accessibilityRole="button"
            disabled={blocked}
            style={[s.primary, blocked && s.disabled]}
            onPress={() => void action("pay")}
          >
            {busy === "pay" && <ActivityIndicator color="#fff" />}
            <Text style={s.white}>Pagar ahora</Text>
          </Pressable>
          {data.mode === "simulated" && (
            <Pressable
              accessibilityRole="button"
              disabled={blocked}
              style={s.secondary}
              onPress={() => void action("simulate")}
            >
              <Text>Simular acreditación webhook</Text>
            </Pressable>
          )}
        </>
      )}
      <Pressable
        accessibilityRole="button"
        disabled={blocked}
        style={s.secondary}
        onPress={() => void action("pdf")}
      >
        {busy === "pdf" && <ActivityIndicator />}
        <Text>Descargar comprobante</Text>
      </Pressable>
      <Pressable
        accessibilityRole="button"
        disabled={blocked}
        style={s.secondary}
        onPress={() => {
          setLoading(true);
          setError("");
          setRevision((v) => v + 1);
          void onUpdated().catch((failure) => setError(errorMessage(failure)));
        }}
      >
        <Text>Consultar estado de pago</Text>
      </Pressable>
    </View>
  );
}
const s = StyleSheet.create({
  panel: {
    padding: 16,
    gap: 12,
    borderWidth: 1,
    borderColor: ui.line,
    borderRadius: ui.radius,
    backgroundColor: ui.surface,
  },
  title: { fontSize: 18, fontWeight: "700" },
  badge: {
    alignSelf: "flex-start",
    padding: 8,
    borderRadius: 6,
    fontWeight: "700",
  },
  ok: { color: ui.successFg, backgroundColor: ui.successBg },
  danger: { color: ui.dangerFg },
  pending: { color: ui.warningFg, backgroundColor: ui.warningBg },
  primary: {
    minHeight: 48,
    padding: 14,
    backgroundColor: ui.accent,
    borderRadius: ui.radius,
    alignItems: "center",
  },
  white: { color: ui.onAccent, fontWeight: "700" },
  secondary: {
    minHeight: 44,
    padding: 12,
    borderWidth: 1,
    borderColor: ui.line,
    borderRadius: ui.radius,
    alignItems: "center",
  },
  disabled: { opacity: 0.4 },
});
