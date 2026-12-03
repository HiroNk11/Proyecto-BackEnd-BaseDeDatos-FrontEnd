import { ui } from "@/constants/commerce";
import { useEffect, useRef, useState } from "react";
import {
  ActivityIndicator,
  Modal,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  TextInput,
  View,
} from "react-native";
import { SafeAreaView } from "react-native-safe-area-context";
import type { CrearPedido } from "../models/Pedido";
import type { Cliente } from "../models/Cliente";
import type { DraftItem } from "../models/OrderDraft";
import { obtenerClientes } from "../services/clienteService";
import { generarBorrador } from "../services/pedidoService";
import {
  draftItems,
  draftReview,
  selectCandidate,
  toCheckout,
} from "../lib/orderDraft";
import { errorMessage } from "../lib/problem";

export default function OrderDraftModal({
  onClose,
  onCheckout,
}: {
  onClose: () => void;
  onCheckout: (order: CrearPedido) => void;
}) {
  const [clients, setClients] = useState<Cliente[]>([]);
  const [loading, setLoading] = useState(true);
  const [revision, setRevision] = useState(0);
  const [client, setClient] = useState(0);
  const [text, setText] = useState("");
  const [items, setItems] = useState<DraftItem[]>([]);
  const [parser, setParser] = useState("");
  const [warnings, setWarnings] = useState<string[]>([]);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const lock = useRef(false);
  const review = draftReview(items);
  useEffect(() => {
    let active = true;
    obtenerClientes()
      .then((data) => {
        if (active) setClients(data.filter((c) => c.activo));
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
  }, [revision]);
  function reset() {
    setItems([]);
    setParser("");
    setWarnings([]);
    setError("");
  }
  async function generate() {
    if (lock.current || !client || text.trim().length < 3) return;
    lock.current = true;
    setBusy(true);
    setError("");
    setItems([]);
    setParser("");
    try {
      const draft = await generarBorrador(text, client);
      setItems(draftItems(draft));
      setParser(draft.parserUtilizado);
      setWarnings(draft.warnings);
    } catch (failure) {
      setError(errorMessage(failure));
    } finally {
      lock.current = false;
      setBusy(false);
    }
  }
  return (
    <Modal
      visible
      animationType="slide"
      onRequestClose={() => {
        if (!busy) onClose();
      }}
    >
      <SafeAreaView style={s.root}>
        <View style={s.header}>
          <View style={s.titleBlock}>
            <Text style={s.title}>Pedido rápido por texto</Text>
            <Text style={s.previewBadge}>Modo Pruebas / Preview</Text>
          </View>
          <Pressable
            accessibilityRole="button"
            disabled={busy}
            onPress={onClose}
            style={s.button}
          >
            <Text>Cerrar</Text>
          </Pressable>
        </View>
        <ScrollView
          contentContainerStyle={s.content}
          keyboardShouldPersistTaps="handled"
        >
          <Text>
            Revisá el borrador antes de llevarlo al carrito. El asistente no
            reserva stock.
          </Text>
          <Text style={s.label}>Cliente del borrador</Text>
          {loading ? (
            <ActivityIndicator />
          ) : (
            clients.map((customer) => (
              <Pressable
                accessibilityRole="button"
                accessibilityState={{ selected: client === customer.id }}
                disabled={busy}
                key={customer.id}
                style={[s.button, client === customer.id && s.selected]}
                onPress={() => {
                  setClient(customer.id);
                  reset();
                }}
              >
                <Text>
                  {customer.nombre} {customer.apellido}
                </Text>
              </Pressable>
            ))
          )}
          {!loading && !clients.length && (
            <Pressable
              accessibilityRole="button"
              style={s.button}
              onPress={() => {
                setLoading(true);
                setError("");
                setRevision((v) => v + 1);
              }}
            >
              <Text>Reintentar carga de clientes</Text>
            </Pressable>
          )}
          <Text style={s.label}>Mensaje del cliente</Text>
          <TextInput
            accessibilityLabel="Mensaje del cliente"
            multiline
            maxLength={400}
            editable={!busy}
            style={s.input}
            placeholder="Necesito 3 remeras negras talle L y 2 buzos grises M"
            value={text}
            onChangeText={(value) => {
              setText(value);
              reset();
            }}
          />
          <Text style={s.previewNote}>
            Función experimental en modo de pruebas (sujeta a auditoría de
            seguridad). Uso exclusivo para armado de borradores de pedidos del
            catálogo.
          </Text>
          <Text>
            Si hay un proveedor IA configurado, se envían el texto y el
            catálogo. Evitá datos personales y de pago.
          </Text>
          <Pressable
            accessibilityRole="button"
            disabled={busy || !client || text.trim().length < 3}
            style={[
              s.primary,
              (busy || !client || text.trim().length < 3) && s.disabled,
            ]}
            onPress={() => void generate()}
          >
            {busy && <ActivityIndicator color="#fff" />}
            <Text style={s.white}>
              {busy ? "Interpretando pedido…" : "Generar borrador"}
            </Text>
          </Pressable>
          {!!error && (
            <Text accessibilityRole="alert" style={s.warning}>
              {error}
            </Text>
          )}
          {!!parser && (
            <Text style={s.label}>
              Borrador · {parser === "fallback" ? "Parser local" : "IA"}
            </Text>
          )}
          {warnings.map((warning, index) => (
            <Text style={s.warning} key={index}>
              {warning}
            </Text>
          ))}
          {items.map((item, index) => (
            <View key={index} style={s.card}>
              <Text style={s.label}>
                {item.nombreProducto || item.textoOriginal}
              </Text>
              <Text style={review.messages[index] === "OK" ? s.ok : s.warning}>
                {review.messages[index]}
              </Text>
              {item.candidatos.map((candidate) => (
                <Pressable
                  accessibilityRole="button"
                  style={s.button}
                  key={candidate.productoId}
                  onPress={() =>
                    setItems((previous) =>
                      previous.map((line, i) =>
                        i === index ? selectCandidate(line, candidate) : line,
                      ),
                    )
                  }
                >
                  <Text>
                    Elegir {candidate.nombreProducto} · stock{" "}
                    {candidate.stockDisponible}
                  </Text>
                </Pressable>
              ))}
              {!!item.productoId && (
                <Text>
                  Stock {item.stockDisponible} · $
                  {item.precioUnitario.toLocaleString("es-AR")}
                </Text>
              )}
              <Text>Cantidad</Text>
              <View style={s.row}>
                <Pressable
                  accessibilityRole="button"
                  accessibilityLabel={`Reducir cantidad del ítem ${index + 1}`}
                  style={s.button}
                  disabled={item.cantidad <= 1}
                  onPress={() =>
                    setItems((previous) =>
                      previous.map((line, i) =>
                        i === index
                          ? {
                              ...line,
                              cantidad: Math.max(1, line.cantidad - 1),
                            }
                          : line,
                      ),
                    )
                  }
                >
                  <Text>−</Text>
                </Pressable>
                <TextInput
                  accessibilityLabel={`Cantidad del ítem ${index + 1}`}
                  keyboardType="number-pad"
                  value={String(item.cantidad)}
                  style={s.quantity}
                  onChangeText={(value) =>
                    setItems((previous) =>
                      previous.map((line, i) =>
                        i === index
                          ? { ...line, cantidad: Number(value) }
                          : line,
                      ),
                    )
                  }
                />
                <Pressable
                  accessibilityRole="button"
                  accessibilityLabel={`Aumentar cantidad del ítem ${index + 1}`}
                  style={s.button}
                  disabled={item.cantidad >= item.stockDisponible}
                  onPress={() =>
                    setItems((previous) =>
                      previous.map((line, i) =>
                        i === index
                          ? { ...line, cantidad: line.cantidad + 1 }
                          : line,
                      ),
                    )
                  }
                >
                  <Text>+</Text>
                </Pressable>
              </View>
              <Pressable
                accessibilityRole="button"
                style={s.button}
                onPress={() =>
                  setItems((previous) => previous.filter((_, i) => i !== index))
                }
              >
                <Text>Quitar ítem {index + 1}</Text>
              </Pressable>
            </View>
          ))}
          {!!parser && !items.length && (
            <Text>Sin ítems. Probá con otro mensaje.</Text>
          )}
        </ScrollView>
        <View style={s.footer}>
          <Text style={s.label}>
            Total válido ${review.total.toLocaleString("es-AR")}
          </Text>
          <Pressable
            accessibilityRole="button"
            disabled={!review.valid || busy}
            style={[s.primary, (!review.valid || busy) && s.disabled]}
            onPress={() => onCheckout(toCheckout(client, items))}
          >
            <Text style={s.white}>Revisar en carrito</Text>
          </Pressable>
        </View>
      </SafeAreaView>
    </Modal>
  );
}
const s = StyleSheet.create({
  root: { flex: 1, backgroundColor: ui.canvas },
  header: {
    padding: 16,
    flexDirection: "row",
    alignItems: "center",
    justifyContent: "space-between",
    gap: 8,
  },
  titleBlock: { flex: 1, gap: 6 },
  previewBadge: {
    color: ui.text,
    backgroundColor: ui.surface,
    borderWidth: 1,
    borderColor: ui.line,
    borderRadius: 6,
    paddingHorizontal: 8,
    paddingVertical: 4,
    alignSelf: "flex-start",
    fontSize: 12,
    fontWeight: "600",
  },
  previewNote: { color: ui.text, fontSize: 13, lineHeight: 19 },
  title: { fontSize: 19, fontWeight: "700" },
  content: { padding: 20, gap: 12 },
  label: { fontWeight: "700", fontSize: 16 },
  button: {
    minHeight: 44,
    padding: 12,
    borderWidth: 1,
    borderColor: ui.line,
    borderRadius: ui.radius,
    justifyContent: "center",
  },
  selected: { backgroundColor: ui.surfaceMuted, borderColor: ui.accent },
  input: {
    minHeight: 110,
    textAlignVertical: "top",
    padding: 12,
    borderWidth: 1,
    borderColor: ui.muted,
    borderRadius: ui.radius,
    backgroundColor: ui.surface,
  },
  primary: {
    minHeight: 48,
    backgroundColor: ui.accent,
    padding: 14,
    borderRadius: ui.radius,
    alignItems: "center",
    gap: 8,
  },
  disabled: { opacity: 0.4 },
  white: { color: ui.onAccent, fontWeight: "700" },
  warning: { color: ui.warningFg },
  ok: { color: ui.successFg },
  card: { padding: 16, gap: 10, backgroundColor: ui.surface, borderRadius: ui.radius },
  row: { flexDirection: "row", gap: 12, alignItems: "center" },
  quantity: {
    fontVariant: ["tabular-nums"],
    minWidth: 70,
    minHeight: 44,
    textAlign: "center",
    borderWidth: 1,
    borderColor: ui.controlLine,
    borderRadius: ui.radius,
  },
  footer: {
    padding: 16,
    gap: 10,
    borderTopWidth: 1,
    borderColor: ui.line,
    backgroundColor: ui.surface,
  },
});
