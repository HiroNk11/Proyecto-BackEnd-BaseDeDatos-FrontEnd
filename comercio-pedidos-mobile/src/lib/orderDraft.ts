import type { CrearPedido } from "../models/Pedido";
import type {
  DraftItem,
  OrderDraft,
  DraftCandidate,
} from "../models/OrderDraft";
export const draftItems = (draft: OrderDraft): DraftItem[] => [
  ...draft.itemsResueltos,
  ...draft.itemsConAdvertencia,
  ...draft.itemsNoReconocidos,
];
export function selectCandidate(
  item: DraftItem,
  candidate: DraftCandidate,
): DraftItem {
  return {
    ...item,
    ...candidate,
    warnings: [],
    candidatos: [],
    estado: "revisado",
  };
}
export function draftReview(items: DraftItem[]) {
  const totals = new Map<number, number>();
  for (const item of items)
    if (item.productoId)
      totals.set(
        item.productoId,
        (totals.get(item.productoId) || 0) + item.cantidad,
      );
  const messages = items.map((item) =>
    !item.productoId
      ? "No encontrado / seleccioná variante"
      : !Number.isSafeInteger(item.cantidad) ||
          item.cantidad <= 0 ||
          item.cantidad > 2147483647
        ? "Cantidad inválida"
        : (totals.get(item.productoId) || 0) > item.stockDisponible
          ? `Stock insuficiente: hay ${item.stockDisponible} disponibles`
          : "OK",
  );
  const total = items.reduce(
    (sum, item, index) =>
      sum +
      (messages[index] === "OK" ? item.precioUnitario * item.cantidad : 0),
    0,
  );
  return {
    messages,
    total,
    valid:
      items.length > 0 &&
      items.length <= 100 &&
      messages.every((message) => message === "OK"),
  };
}
export function toCheckout(clienteId: number, items: DraftItem[]): CrearPedido {
  if (!clienteId || !draftReview(items).valid)
    throw new Error("Revisá los ítems antes de continuar.");
  const grouped = new Map<number, number>();
  for (const item of items)
    grouped.set(
      item.productoId!,
      (grouped.get(item.productoId!) || 0) + item.cantidad,
    );
  return {
    clienteId,
    detalles: [...grouped].map(([productoId, cantidad]) => ({
      productoId,
      cantidad,
    })),
  };
}
// Memory only: identical retries retain their key; editing the payload starts another attempt.
export function createOrderAttempt(newKey: () => string) {
  let fingerprint = "";
  let key = "";
  return {
    keyFor(order: CrearPedido): string {
      const grouped = new Map<number, number>();
      for (const line of order.detalles)
        grouped.set(
          line.productoId,
          (grouped.get(line.productoId) || 0) + line.cantidad,
        );
      const next = JSON.stringify([
        order.clienteId,
        [...grouped].sort((a, b) => a[0] - b[0]),
      ]);
      if (next !== fingerprint || !key) {
        fingerprint = next;
        key = newKey();
      }
      return key;
    },
    complete() {
      fingerprint = "";
      key = "";
    },
  };
}
