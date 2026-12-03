import { useRef, useState } from "react";
import type { Cliente } from "../models/Cliente";
import type { CrearPedido } from "../models/Pedido";
import type { DraftItem } from "../models/OrderDraft";
import { generarBorrador } from "../services/pedidoService";
import {
  draftItems,
  draftReview,
  selectCandidate,
  toCheckout,
} from "../lib/orderDraft";
import { errorMessage } from "../lib/problem";
import Modal from "./ui/Modal";

export default function OrderDraftAssistant({
  clients,
  onClose,
  onCheckout,
}: {
  clients: Cliente[];
  onClose: () => void;
  onCheckout: (order: CrearPedido) => void;
}) {
  const [client, setClient] = useState(0);
  const [text, setText] = useState("");
  const [items, setItems] = useState<DraftItem[]>([]);
  const [parser, setParser] = useState("");
  const [warnings, setWarnings] = useState<string[]>([]);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const lock = useRef(false);
  const review = draftReview(items);
  function reset() {
    setItems([]);
    setParser("");
    setWarnings([]);
    setError("");
  }
  async function generate() {
    if (lock.current) return;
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
    <Modal title="Crear pedido con asistente" busy={busy} onClose={onClose}>
      <p className="preview-badge">Modo Pruebas / Preview</p>
      <p>
        Revisá el borrador antes de confirmar. El stock se reserva en el
        checkout.
      </p>
      <form
        className="checkout-form copilot-form"
        onSubmit={(event) => {
          event.preventDefault();
          void generate();
        }}
      >
        <label>
          Cliente del borrador
          <select
            aria-label="Cliente del borrador"
            required
            value={client || ""}
            disabled={busy}
            onChange={(event) => {
              setClient(Number(event.target.value));
              reset();
            }}
          >
            <option value="">Seleccioná un cliente</option>
            {clients
              .filter((c) => c.activo)
              .map((c) => (
                <option key={c.id} value={c.id}>
                  {c.nombre} {c.apellido}
                </option>
              ))}
          </select>
        </label>
        <label>
          Mensaje del cliente
          <textarea
            required
            minLength={3}
            maxLength={400}
            rows={4}
            value={text}
            disabled={busy}
            placeholder="Necesito 3 remeras negras talle L y 2 buzos grises M"
            onChange={(event) => {
              setText(event.target.value);
              reset();
            }}
          />
        </label>
        <small>
          Función experimental en modo de pruebas (sujeta a auditoría de
          seguridad). Uso exclusivo para armado de borradores de pedidos del
          catálogo.
        </small>
        <small>
          {import.meta.env.VITE_SHOWCASE === "true"
            ? "Modo local: no se envía el texto a servicios externos."
            : "Si se configuró un proveedor IA, el texto y el catálogo activo se envían a ese proveedor. No pegues datos personales ni medios de pago."}
        </small>
        <button
          className="btn btn-primary"
          disabled={busy || !client || text.trim().length < 3}
        >
          {busy && <span className="spinner" />}
          {busy ? "Interpretando pedido…" : "Generar borrador"}
        </button>
      </form>
      {error && (
        <div role="alert" className="error-message">
          {error}
        </div>
      )}
      {parser && (
        <section
          className="draft-preview"
          aria-label="Borrador para revisar"
          aria-live="polite"
        >
          <p className="section-eyebrow">
            BORRADOR · {parser === "fallback" ? "PARSER LOCAL" : "IA"}
          </p>
          {warnings.map((warning, i) => (
            <p role="status" key={i}>
              {warning}
            </p>
          ))}
          {items.map((item, index) => (
            <article className="draft-line" key={index}>
              <div>
                <strong>{item.nombreProducto || item.textoOriginal}</strong>
                <p
                  className={
                    review.messages[index] === "OK"
                      ? "draft-ok"
                      : "draft-warning"
                  }
                >
                  {review.messages[index]}
                </p>
                {item.candidatos.length > 0 && (
                  <label>
                    Seleccionar variante
                    <select
                      value=""
                      onChange={(event) => {
                        const candidate = item.candidatos.find(
                          (c) => c.productoId === Number(event.target.value),
                        );
                        if (candidate)
                          setItems((previous) =>
                            previous.map((line, i) =>
                              i === index
                                ? selectCandidate(line, candidate)
                                : line,
                            ),
                          );
                      }}
                    >
                      <option value="">Revisá las coincidencias</option>
                      {item.candidatos.map((c) => (
                        <option value={c.productoId} key={c.productoId}>
                          {c.nombreProducto} · stock {c.stockDisponible}
                        </option>
                      ))}
                    </select>
                  </label>
                )}
                {item.productoId && (
                  <small>
                    Stock {item.stockDisponible} · $
                    {item.precioUnitario.toLocaleString("es-AR")} por unidad
                  </small>
                )}
              </div>
              <label>
                Cantidad del ítem {index + 1}
                <input
                  type="number"
                  min={1}
                  max={item.stockDisponible || 2147483647}
                  value={item.cantidad}
                  onChange={(event) =>
                    setItems((previous) =>
                      previous.map((line, i) =>
                        i === index
                          ? { ...line, cantidad: Number(event.target.value) }
                          : line,
                      ),
                    )
                  }
                />
              </label>
              <button
                className="btn btn-secondary"
                onClick={() =>
                  setItems((previous) => previous.filter((_, i) => i !== index))
                }
              >
                Quitar ítem {index + 1}
              </button>
            </article>
          ))}
          {!items.length && (
            <p>El borrador está vacío. Probá con otro mensaje.</p>
          )}
          <div className="checkout-summary">
            <div>
              <small>Total de ítems válidos · precios de la API</small>
              <strong>${review.total.toLocaleString("es-AR")}</strong>
            </div>
            <button
              className="btn btn-primary"
              disabled={!review.valid}
              onClick={() => onCheckout(toCheckout(client, items))}
            >
              Revisar en checkout
            </button>
          </div>
          {!review.valid && items.length > 0 && (
            <p>
              Corregí las cantidades, seleccioná las variantes o quitá los ítems
              sin resolver para continuar.
            </p>
          )}
        </section>
      )}
    </Modal>
  );
}
