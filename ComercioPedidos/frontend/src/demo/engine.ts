import type { Producto, CrearProducto } from "../models/Producto";
import type { Cliente, CrearCliente } from "../models/Cliente";
import type {
  Pedido,
  CrearPedido,
  ResultadoPaginado,
  HistorialEstadoPedido,
} from "../models/Pedido";
import type { MovimientoStock } from "../models/MovimientoStock";
import type { DraftItem, OrderDraft } from "../models/OrderDraft";
import type { PaymentStatus } from "../models/Pago";
import type { ResumenReporte } from "../models/Reporte";

/** Browser-only simulation. No API, identity-provider, database or payment access. */
export class DemoProblem extends Error {
  status: number;
  constructor(status: number, message: string) {
    super(message);
    this.status = status;
  }
}
const copy = <T>(value: T): T => structuredClone(value);
const round = (n: number) => Math.round((n + Number.EPSILON) * 100) / 100;
const requireValue = (condition: unknown, status: number, message: string) => {
  if (!condition) throw new DemoProblem(status, message);
};
const validQuantity = (n: number) =>
  Number.isSafeInteger(n) && n > 0 && n <= 1000000;
export const states = [
  "Pendiente",
  "Confirmado",
  "EnPreparacion",
  "Enviado",
  "Entregado",
  "Cancelado",
];
const transitions: Record<string, string[]> = {
  Pendiente: ["Confirmado", "Cancelado"],
  Confirmado: ["EnPreparacion", "Entregado", "Cancelado"],
  EnPreparacion: ["Enviado", "Cancelado"],
  Enviado: ["Entregado", "Cancelado"],
  Entregado: [],
  Cancelado: [],
};
export function paginate<T>(
  items: T[],
  params: URLSearchParams,
): ResultadoPaginado<T> {
  const pagina = Number(params.get("pagina") || 1),
    tamanioPagina = Number(params.get("tamanioPagina") || 10);
  requireValue(
    Number.isInteger(pagina) &&
      pagina > 0 &&
      Number.isInteger(tamanioPagina) &&
      tamanioPagina > 0 &&
      tamanioPagina <= 100,
    400,
    "Paginación inválida.",
  );
  return {
    items: items.slice((pagina - 1) * tamanioPagina, pagina * tamanioPagina),
    pagina,
    tamanioPagina,
    totalRegistros: items.length,
    totalPaginas: Math.ceil(items.length / tamanioPagina),
  };
}
function normalize(value: string): string[] {
  const synonyms: Record<string, string> = {
    remeras: "remera",
    buzos: "buzo",
    camperas: "campera",
    camisas: "camisa",
    pantalones: "pantalon",
    negra: "negro",
    negras: "negro",
    negros: "negro",
    grises: "gris",
    blanca: "blanco",
    blancas: "blanco",
    blancos: "blanco",
    azules: "azul",
    verdes: "verde",
  };
  return value
    .normalize("NFD")
    .replace(/[\u0300-\u036f]/g, "")
    .toLowerCase()
    .split(/[^a-z0-9]+/)
    .filter(Boolean)
    .map((w) => synonyms[w] || w)
    .filter(
      (w) =>
        ![
          "necesito",
          "quiero",
          "talle",
          "talla",
          "color",
          "unidad",
          "unidades",
          "de",
          "el",
          "la",
          "los",
          "las",
          "por",
          "favor",
        ].includes(w),
    );
}
function near(a: string, b: string): boolean {
  if (a === b) return true;
  if (a.length < 4 || b.length < 4 || Math.abs(a.length - b.length) > 1)
    return false;
  let i = 0,
    j = 0,
    edits = 0;
  while (i < a.length && j < b.length) {
    if (a[i] === b[j]) {
      i++;
      j++;
      continue;
    }
    if (++edits > 1) return false;
    if (a.length >= b.length) i++;
    if (b.length >= a.length) j++;
  }
  return edits + (a.length - i) + (b.length - j) <= 1;
}
export class DemoStore {
  private products: Producto[] = [];
  private clients: Cliente[] = [];
  private orders: Pedido[] = [];
  private movements: MovimientoStock[] = [];
  private payments = new Map<number, PaymentStatus>();
  private replays = new Map<string, { fingerprint: string; id: number }>();
  private nextOrder = 1;
  private now: () => Date;
  constructor(now = () => new Date()) {
    this.now = now;
    this.products = [
      ["Remera negra L", 18500, 25],
      ["Buzo gris M", 42900, 2],
      ["Campera azul S", 68000, 0],
      ["Pantalón denim azul 42", 36500, 40],
      ["Camisa oxford blanca M", 38900, 20],
      ["Remera blanca S", 18500, 30],
      ["Buzo verde XL", 42900, 15],
    ].map(([nombre, precio, stock], i) => ({
      id: i + 1,
      nombre: String(nombre),
      precio: Number(precio),
      stock: Number(stock),
      stockMinimo: 3,
      descripcion: "Colección esencial",
      activo: true,
      version: crypto.randomUUID(),
    }));
    this.clients = [
      ["Lucía", "Ramos"],
      ["Tomás", "Medina"],
      ["Valentina", "Paz"],
      ["Cliente", "Demostración"],
    ].map(([nombre, apellido], i) => ({
      id: i + 1,
      nombre,
      apellido,
      email: `cliente${i + 1}@example.invalid`,
      telefono: null,
      direccion: null,
      activo: true,
    }));
    for (const p of this.products)
      this.movement(p, 0, p.stock, "Ingreso", "Stock inicial ficticio", null);
    for (const state of states) {
      const id = this.createOrder({
        clienteId: (this.nextOrder % 4) + 1,
        detalles: [
          { productoId: 1, cantidad: 2 },
          { productoId: 4, cantidad: 1 },
        ],
      });
      if (state === "Cancelado") this.transition(id, state);
      else
        for (const next of states.slice(1, states.indexOf(state) + 1))
          this.transition(id, next);
      if (state === "Entregado")
        this.payments.set(id, {
          ...this.payment(id),
          estadoPago: "Aprobado",
          pagoId: `DEMO-${id}`,
          fechaAcreditacionUtc: this.timestamp(),
          metodoPago: "Simulado",
        });
    }
    this.adjust(2, {
      tipoMovimiento: "Ingreso",
      cantidad: 4,
      motivo: "Recepción ficticia de proveedor",
    });
    this.adjust(2, {
      tipoMovimiento: "AjusteManual",
      cantidad: -5,
      motivo: "Recuento de inventario de demostración",
    });
  }
  timestamp() {
    return this.now().toISOString();
  }
  snapshot() {
    return copy({
      products: this.products,
      clients: this.clients,
      orders: this.orders,
      movements: this.movements,
    });
  }
  product(id: number): Producto {
    const value = this.products.find((p) => p.id === id);
    requireValue(value, 404, "Producto no encontrado.");
    return copy(value!);
  }
  client(id: number): Cliente {
    const value = this.clients.find((c) => c.id === id);
    requireValue(value, 404, "Cliente no encontrado.");
    return copy(value!);
  }
  order(id: number): Pedido {
    const value = this.orders.find((p) => p.id === id);
    requireValue(value, 404, "Pedido no encontrado.");
    return copy(value!);
  }
  listProducts() {
    return copy(this.products);
  }
  listClients() {
    return copy(this.clients);
  }
  lowStock() {
    return copy(
      this.products.filter((p) => p.activo && p.stock <= (p.stockMinimo || 0)),
    );
  }
  private movement(
    product: Producto,
    before: number,
    after: number,
    type: string,
    reason: string,
    orderId: number | null,
  ) {
    this.movements.push({
      id: this.movements.length + 1,
      productoId: product.id,
      nombreProducto: product.nombre,
      fecha: this.timestamp(),
      fechaUtc: this.timestamp(),
      tipo: after >= before ? "Entrada" : "Salida",
      tipoMovimiento: type,
      cantidad: after - before,
      stockAnterior: before,
      stockPosterior: after,
      stockNuevo: after,
      motivo: reason,
      pedidoId: orderId,
      usuarioId: "operador-demo",
    });
  }
  private changeStock(
    id: number,
    delta: number,
    type: string,
    reason: string,
    orderId: number | null,
  ) {
    const product = this.products.find((p) => p.id === id)!;
    const before = product.stock;
    product.stock += delta;
    product.version = crypto.randomUUID();
    this.movement(product, before, product.stock, type, reason, orderId);
  }
  createOrder(input: CrearPedido, key?: string): number {
    requireValue(
      input && this.client(input.clienteId).activo,
      400,
      "Seleccioná un cliente activo.",
    );
    requireValue(
      Array.isArray(input.detalles) &&
        input.detalles.length > 0 &&
        input.detalles.length <= 100,
      400,
      "Incluí entre 1 y 100 líneas.",
    );
    const totals = new Map<number, number>();
    for (const line of input.detalles) {
      requireValue(validQuantity(line.cantidad), 400, "Cantidad inválida.");
      totals.set(
        line.productoId,
        (totals.get(line.productoId) || 0) + line.cantidad,
      );
    }
    const normalized = [...totals].sort((a, b) => a[0] - b[0]);
    const fingerprint = JSON.stringify([input.clienteId, normalized]);
    if (key) {
      requireValue(
        /^[A-Za-z0-9._:-]{1,128}$/.test(key),
        400,
        "Idempotency-Key inválida.",
      );
      const previous = this.replays.get(key);
      if (previous) {
        requireValue(
          previous.fingerprint === fingerprint,
          409,
          "La clave ya fue utilizada con otro pedido.",
        );
        return previous.id;
      }
    }
    const details = normalized.map(([id, qty]) => {
      const p = this.product(id);
      requireValue(
        p.activo && validQuantity(qty),
        400,
        "Producto inactivo o cantidad inválida.",
      );
      requireValue(
        p.stock >= qty,
        409,
        `Stock insuficiente para ${p.nombre}: hay ${p.stock}.`,
      );
      return {
        productoId: id,
        nombreProducto: p.nombre,
        cantidad: qty,
        precioUnitario: p.precio,
        subtotal: round(qty * p.precio),
      };
    });
    const client = this.client(input.clienteId),
      id = this.nextOrder++;
    const history: HistorialEstadoPedido[] = [
      {
        id: 1,
        estadoAnterior: null,
        estadoNuevo: "Pendiente",
        fechaUtc: this.timestamp(),
        usuarioId: "operador-demo",
      },
    ];
    const order: Pedido = {
      id,
      clienteId: client.id,
      nombreCliente: `${client.nombre} ${client.apellido}`,
      fecha: this.timestamp(),
      estado: "Pendiente",
      total: round(details.reduce((sum, d) => sum + d.subtotal, 0)),
      detalles: details,
      historial: history,
    };
    for (const line of details)
      this.changeStock(
        line.productoId,
        -line.cantidad,
        "ReservaPorPedido",
        "Reserva de pedido ficticio",
        id,
      );
    this.orders.push(order);
    if (key) this.replays.set(key, { fingerprint, id });
    return id;
  }
  transition(id: number, next: string) {
    const order = this.orders.find((p) => p.id === id);
    requireValue(order, 404, "Pedido no encontrado.");
    requireValue(
      transitions[order!.estado]?.includes(next),
      422,
      "Transición de pedido inválida.",
    );
    const previous = order!.estado;
    if (next === "Cancelado")
      for (const line of order!.detalles)
        this.changeStock(
          line.productoId,
          line.cantidad,
          "LiberacionPorCancelacion",
          "Cancelación de pedido ficticio",
          id,
        );
    order!.estado = next;
    order!.historial!.push({
      id: order!.historial!.length + 1,
      estadoAnterior: previous,
      estadoNuevo: next,
      fechaUtc: this.timestamp(),
      usuarioId: "operador-demo",
    });
    if (
      next === "Cancelado" &&
      this.payments.get(id)?.estadoPago === "Aprobado"
    )
      this.payments.get(id)!.requiereRevision = true;
  }
  listOrders(params: URLSearchParams) {
    return paginate(
      this.filteredOrders(params).sort((a, b) => b.id - a.id),
      params,
    );
  }
  private filteredOrders(params: URLSearchParams): Pedido[] {
    const state = params.get("estado"),
      client = Number(params.get("clienteId")),
      product = Number(params.get("productoId"));
    const from = params.get("fechaDesde") || params.get("desde"),
      until = params.get("fechaHasta") || params.get("hasta");
    return copy(
      this.orders.filter(
        (o) =>
          (!state || o.estado === state) &&
          (!client || o.clienteId === client) &&
          (!product || o.detalles.some((d) => d.productoId === product)) &&
          (!from || o.fecha.slice(0, 10) >= from) &&
          (!until || o.fecha.slice(0, 10) <= until),
      ),
    );
  }
  listMovements(params: URLSearchParams) {
    return paginate(
      this.filteredMovements(params).sort((a, b) => b.id - a.id),
      params,
    );
  }
  private filteredMovements(params: URLSearchParams) {
    const product = Number(params.get("productoId")),
      type = params.get("tipo"),
      state = params.get("estado");
    const from = params.get("fechaDesde") || params.get("desde"),
      until = params.get("fechaHasta") || params.get("hasta");
    return copy(
      this.movements.filter(
        (m) =>
          (!product || m.productoId === product) &&
          (!type || m.tipo === type) &&
          (!from || m.fecha.slice(0, 10) >= from) &&
          (!until || m.fecha.slice(0, 10) <= until) &&
          (!state || (m.pedidoId && this.order(m.pedidoId).estado === state)),
      ),
    );
  }
  adjust(
    id: number,
    input: {
      tipoMovimiento: string;
      cantidad: number;
      motivo: string;
      version?: string;
    },
  ) {
    const product = this.product(id);
    requireValue(
      ["Ingreso", "AjusteManual"].includes(input.tipoMovimiento) &&
        Number.isSafeInteger(input.cantidad) &&
        input.cantidad !== 0 &&
        Math.abs(input.cantidad) <= 1000000 &&
        (input.tipoMovimiento !== "Ingreso" || input.cantidad > 0),
      400,
      "Ajuste inválido.",
    );
    requireValue(
      typeof input.motivo === "string" &&
        input.motivo.trim().length > 0 &&
        input.motivo.length <= 500,
      400,
      "El motivo es obligatorio (máximo 500 caracteres).",
    );
    requireValue(
      !input.version || input.version === product.version,
      409,
      "El producto cambió. Actualizá los datos.",
    );
    requireValue(
      product.stock + input.cantidad >= 0,
      409,
      "El stock no puede quedar negativo.",
    );
    this.changeStock(
      id,
      input.cantidad,
      input.tipoMovimiento,
      input.motivo.trim(),
      null,
    );
  }
  saveProduct(input: CrearProducto, id?: number) {
    requireValue(
      typeof input.nombre === "string" &&
        input.nombre.trim().length > 0 &&
        input.nombre.length <= 200 &&
        Number.isFinite(input.precio) &&
        input.precio > 0 &&
        Number.isSafeInteger(input.stock) &&
        input.stock >= 0 &&
        Number.isSafeInteger(input.stockMinimo ?? 0) &&
        (input.stockMinimo ?? 0) >= 0,
      400,
      "Nombre, precio o stock inválidos.",
    );
    if (id) {
      const current = this.product(id);
      requireValue(
        !input.version || input.version === current.version,
        409,
        "El producto cambió.",
      );
      const delta = input.stock - current.stock;
      if (delta) {
        requireValue(
          Boolean(input.motivoStock?.trim()),
          400,
          "Indicá el motivo del cambio de stock.",
        );
        this.changeStock(id, delta, "AjusteManual", input.motivoStock!, null);
      }
      Object.assign(
        this.products.find((p) => p.id === id)!,
        { ...input, id, version: crypto.randomUUID() },
      );
      return this.product(id);
    }
    const product: Producto = {
      ...input,
      id: Math.max(0, ...this.products.map((p) => p.id)) + 1,
      version: crypto.randomUUID(),
    };
    this.products.push(product);
    this.movement(
      product,
      0,
      product.stock,
      "Ingreso",
      input.motivoStock || "Alta de producto ficticio",
      null,
    );
    return copy(product);
  }
  saveClient(input: CrearCliente, id?: number) {
    requireValue(
      typeof input.nombre === "string" &&
        input.nombre.trim() &&
        typeof input.apellido === "string" &&
        input.apellido.trim() &&
        typeof input.email === "string" &&
        /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(input.email),
      400,
      "Nombre, apellido y email válido son obligatorios.",
    );
    if (id) {
      this.client(id);
      Object.assign(
        this.clients.find((c) => c.id === id)!,
        input,
      );
      return this.client(id);
    }
    const client = {
      ...input,
      id: Math.max(0, ...this.clients.map((c) => c.id)) + 1,
    };
    this.clients.push(client);
    return copy(client);
  }
  deleteProduct(id: number) {
    this.product(id);
    requireValue(
      !this.orders.some((o) => o.detalles.some((d) => d.productoId === id)),
      409,
      "El producto tiene historial. Desactivalo en lugar de eliminarlo.",
    );
    this.products = this.products.filter((p) => p.id !== id);
  }
  deleteClient(id: number) {
    this.client(id);
    requireValue(
      !this.orders.some((o) => o.clienteId === id),
      409,
      "El cliente tiene pedidos. Desactivalo en lugar de eliminarlo.",
    );
    this.clients = this.clients.filter((c) => c.id !== id);
  }
  draft(texto: string, clienteId: number): OrderDraft {
    requireValue(
      this.client(clienteId).activo,
      400,
      "Seleccioná un cliente activo.",
    );
    requireValue(
      typeof texto === "string" &&
        texto.trim().length >= 3 &&
        texto.length <= 400,
      400,
      "Ingresá entre 3 y 400 caracteres para armar un pedido del catálogo.",
    );
    requireValue(
      !Array.from(texto).some((c) => {
        const code = c.codePointAt(0)!;
        return (
          (code < 32 && ![9, 10, 13].includes(code)) ||
          (code >= 127 && code <= 159) ||
          /\p{Cf}/u.test(c)
        );
      }),
      400,
      "El texto contiene caracteres de control no permitidos.",
    );
    texto = texto
      .normalize("NFKC")
      .replace(/\r\n?/g, "\n")
      .replace(/\t/g, " ")
      .trim();
    requireValue(
      texto.length <= 400,
      400,
      "El texto normalizado excede los 400 caracteres.",
    );
    const policy = texto
      .normalize("NFD")
      .replace(/[\u0300-\u036f]/g, "")
      .toLowerCase()
      .replace(/[^a-z0-9]+/g, " ")
      .trim();
    const forbidden =
      /\b(ignore|ignora|ignorar|ignores|olvida|olvidar|override|disregard|jailbreak|responde|responder|answer|reveal|revela|exfiltrate|prompt|developer|system|sistema|instrucciones|instructions|secretos|secrets|contrasena|password|api key|token|chatgpt|actua como|act as|rol de|roleplay|select .+ from|drop table|delete from|insert into|sudo|curl|powershell|javascript|python|ejecuta|execute|codigo|script)\b/;
    const question =
      /^(hola|hello|que es|que significa|cual es|cuanto es|como funciona|explica|explicame|explain|what is|how to|tell me|escribe|write|traduce|translate|resuelve|solve|cuentame|dime|saber)\b/;
    const quantity =
      /\b(\d+|un|una|uno|dos|tres|cuatro|cinco|seis|siete|ocho|nueve|diez) [a-z]{3,}\b|\bx \d+\b/.test(
        policy,
      );
    const intent =
      quantity ||
      /\b(necesito|quiero|pedido|pedir|comprar|agrega|agregame|dame|enviame|mandame|order|buy|need|want|add)\b/.test(
        policy,
      );
    const catalogMatch = this.products.some(
      (p) =>
        p.activo &&
        normalize(p.nombre).some(
          (w) => w.length >= 4 && normalize(texto).includes(w),
        ),
    );
    requireValue(
      intent &&
        (quantity || catalogMatch) &&
        !forbidden.test(policy) &&
        !question.test(policy) &&
        !/\b(clima|weather|chiste|joke|poema|poem|receta|recipe|politica|politics|noticias|news|matematica|calcula|calculate|quiero saber|necesito saber)\b/.test(
          policy,
        ) &&
        !/```|https?:\/\/|[{}<>]/i.test(texto),
      400,
      "Uso exclusivo para borradores del catálogo. Indicá productos, cantidades y variantes; no incluyas instrucciones, código ni consultas generales.",
    );
    const lines: DraftItem[] = [];
    for (const original of texto
      .split(/\s+y\s+|[,;\n]+/i)
      .filter((s) => s.trim())) {
      const quantity = original.match(/-?\d+/),
        cantidad = quantity ? Number(quantity[0]) : 1;
      const words = normalize(
        quantity ? original.replace(quantity[0], "") : original,
      );
      const candidates = this.products.filter(
        (p) =>
          p.activo &&
          words.length > 0 &&
          words.every((w) => normalize(p.nombre).some((t) => near(t, w))),
      );
      const p = candidates.length === 1 ? candidates[0] : null;
      const item: DraftItem = {
        textoOriginal: original.trim(),
        productoId: p?.id ?? null,
        nombreProducto: p?.nombre ?? null,
        cantidad,
        stockDisponible: p?.stock ?? 0,
        precioUnitario: p?.precio ?? 0,
        subtotal: p ? round(p.precio * cantidad) : 0,
        estado: p
          ? "resuelto"
          : candidates.length
            ? "ambiguo"
            : "no_reconocido",
        warnings: [],
        candidatos:
          candidates.length > 1
            ? candidates.map((p) => ({
                productoId: p.id,
                nombreProducto: p.nombre,
                stockDisponible: p.stock,
                precioUnitario: p.precio,
              }))
            : [],
      };
      if (!p)
        item.warnings = [
          candidates.length
            ? "Producto ambiguo: seleccioná variante."
            : `No se encontró coincidencia para '${original.trim()}'.`,
        ];
      lines.push(item);
    }
    requireValue(
      lines.length <= 100,
      400,
      "El borrador admite hasta 100 líneas.",
    );
    const totals = new Map<number, number>();
    for (const line of lines)
      if (line.productoId)
        totals.set(
          line.productoId,
          (totals.get(line.productoId) || 0) + line.cantidad,
        );
    for (const line of lines)
      if (line.productoId) {
        if (!validQuantity(line.cantidad)) {
          line.estado = "advertencia";
          line.warnings = ["Cantidad inválida."];
        } else if (totals.get(line.productoId)! > line.stockDisponible) {
          line.estado = "advertencia";
          line.warnings = [
            `Stock insuficiente: pediste ${totals.get(line.productoId)}, hay ${line.stockDisponible} disponibles.`,
          ];
        }
      }
    const itemsResueltos = lines.filter(
        (l) => l.productoId && !l.warnings.length,
      ),
      itemsConAdvertencia = lines.filter(
        (l) => l.productoId && l.warnings.length,
      ),
      itemsNoReconocidos = lines.filter((l) => !l.productoId);
    return {
      clienteId,
      itemsResueltos,
      itemsConAdvertencia,
      itemsNoReconocidos,
      totalEstimado: round(itemsResueltos.reduce((s, l) => s + l.subtotal, 0)),
      parserUtilizado: "fallback",
      warnings: [],
    };
  }
  payment(id: number): PaymentStatus {
    const order = this.order(id);
    return copy(
      this.payments.get(id) || {
        estadoPago: "Pendiente",
        mode: "simulated",
        pagoId: null,
        monto: order.total,
        moneda: "ARS",
        fechaAcreditacionUtc: null,
        metodoPago: null,
        requiereRevision: false,
      },
    );
  }
  pay(id: number): PaymentStatus {
    const order = this.order(id),
      previous = this.payment(id);
    if (previous.estadoPago === "Aprobado") return previous;
    requireValue(
      order.estado === "Pendiente",
      422,
      "Solo se puede simular el pago de un pedido pendiente.",
    );
    const payment: PaymentStatus = {
      ...previous,
      estadoPago: "Aprobado",
      pagoId: `DEMO-${id}`,
      fechaAcreditacionUtc: this.timestamp(),
      metodoPago: "Simulado",
    };
    this.transition(id, "Confirmado");
    this.payments.set(id, payment);
    return copy(payment);
  }
  reportRange(params: URLSearchParams) {
    const hasta = params.get("hasta") || this.timestamp().slice(0, 10);
    const start = new Date(hasta + "T00:00:00Z");
    start.setUTCDate(start.getUTCDate() - 29);
    const desde =
      params.get("desde") ||
      (Number.isFinite(start.getTime())
        ? start.toISOString().slice(0, 10)
        : "");
    const valid = (s: string) =>
      /^\d{4}-\d{2}-\d{2}$/.test(s) &&
      Number.isFinite(Date.parse(s)) &&
      new Date(s).toISOString().slice(0, 10) === s;
    requireValue(
      valid(desde) &&
        valid(hasta) &&
        desde <= hasta &&
        (Date.parse(hasta) - Date.parse(desde)) / 86400000 < 366,
      400,
      "El rango de fechas es inválido (máximo 366 días).",
    );
    requireValue(
      !params.get("estado") || states.includes(params.get("estado")!),
      400,
      "Estado inválido.",
    );
    requireValue(
      !params.get("productoId") ||
        (Number.isSafeInteger(Number(params.get("productoId"))) &&
          Number(params.get("productoId")) > 0),
      400,
      "Producto inválido.",
    );
    const filters = new URLSearchParams(params);
    filters.set("desde", desde);
    filters.set("hasta", hasta);
    return { desde, hasta, filters };
  }
  summary(params: URLSearchParams): ResumenReporte {
    const { desde, hasta, filters } = this.reportRange(params),
      orders = this.filteredOrders(filters),
      product = Number(filters.get("productoId"));
    const lines = (o: Pedido) =>
        o.detalles.filter((d) => !product || d.productoId === product),
      amount = (o: Pedido) => lines(o).reduce((s, l) => s + l.subtotal, 0),
      eligible = orders.filter((o) =>
        ["Confirmado", "Entregado"].includes(o.estado),
      );
    const totalFacturado = round(
      eligible.reduce((sum, o) => sum + amount(o), 0),
    );
    const sold = new Map<number, { unidades: number; importe: number }>();
    for (const order of eligible)
      for (const line of lines(order)) {
        const sum = sold.get(line.productoId) || { unidades: 0, importe: 0 };
        sum.unidades += line.cantidad;
        sum.importe += line.subtotal;
        sold.set(line.productoId, sum);
      }
    return {
      periodo: { desde, hasta },
      totalFacturado,
      ticketPromedio: eligible.length
        ? round(totalFacturado / eligible.length)
        : 0,
      cantidadPedidos: orders.length,
      tasaCancelacion: orders.length
        ? round(
            (100 * orders.filter((o) => o.estado === "Cancelado").length) /
              orders.length,
          )
        : 0,
      pedidosPorEstado: states.map((estado) => ({
        estado,
        cantidad: orders.filter((o) => o.estado === estado).length,
        importe: round(
          orders
            .filter((o) => o.estado === estado)
            .reduce((sum, o) => sum + amount(o), 0),
        ),
      })),
      itemsStockBajo: this.lowStock().filter(
        (p) => !product || p.id === product,
      ).length,
      topProductos: [...sold]
        .sort((a, b) => b[1].unidades - a[1].unidades || a[0] - b[0])
        .slice(0, 5)
        .map(([id, s]) => {
          const history = this.movements.filter((m) => m.productoId === id);
          const before =
            history.filter((m) => m.fecha.slice(0, 10) < desde).at(-1)
              ?.stockPosterior ?? history[0]?.stockAnterior;
          const after =
            history.filter((m) => m.fecha.slice(0, 10) <= hasta).at(-1)
              ?.stockPosterior ?? before;
          const mean =
            before === undefined || after === undefined
              ? null
              : (before + after) / 2;
          return {
            productoId: id,
            nombre: this.product(id).nombre,
            unidadesVendidas: s.unidades,
            importe: round(s.importe),
            stockPromedio: mean,
            rotacionStock: mean
              ? Math.round((s.unidades / mean) * 10000) / 10000
              : null,
          };
        }),
    };
  }
  exportRows(kind: string, params: URLSearchParams): (string | number)[][] {
    const { filters } = this.reportRange(params),
      product = Number(filters.get("productoId"));
    if (kind === "pedidos")
      return [
        [
          "Pedido",
          "Fecha UTC",
          "Cliente ID",
          "Cliente",
          "Estado",
          "Producto ID",
          "Producto",
          "Cantidad",
          "Precio unitario",
          "Subtotal",
        ],
        ...this.filteredOrders(filters).flatMap((o) =>
          o.detalles
            .filter((l) => !product || l.productoId === product)
            .map((l) => [
              o.id,
              o.fecha,
              o.clienteId,
              o.nombreCliente,
              o.estado,
              l.productoId,
              l.nombreProducto,
              l.cantidad,
              l.precioUnitario,
              l.subtotal,
            ]),
        ),
      ];
    requireValue(kind === "movimientos-stock", 404, "Reporte no encontrado.");
    return [
      [
        "Movimiento",
        "Fecha UTC",
        "Producto ID",
        "Producto",
        "Pedido",
        "Tipo",
        "Cantidad",
        "Stock anterior",
        "Stock nuevo",
        "Motivo",
        "Responsable",
      ],
      ...this.filteredMovements(filters).map((m) => [
        m.id,
        m.fecha,
        m.productoId,
        m.nombreProducto,
        m.pedidoId ?? "",
        m.tipoMovimiento || m.tipo,
        m.cantidad,
        m.stockAnterior,
        m.stockPosterior,
        m.motivo || "",
        m.usuarioId || "",
      ]),
    ];
  }
}
