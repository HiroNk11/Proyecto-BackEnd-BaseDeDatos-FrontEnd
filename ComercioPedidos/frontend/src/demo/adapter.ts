import {
  AxiosError,
  AxiosHeaders,
  type AxiosAdapter,
  type AxiosResponse,
} from "axios";
import { DemoProblem, DemoStore } from "./engine";
import { csv, xlsx, receipt } from "./files";
import type { CrearPedido } from "../models/Pedido";
import type { CrearProducto } from "../models/Producto";
import type { CrearCliente } from "../models/Cliente";

export function showcaseAdapter(
  store: DemoStore,
  apiBase: string,
): AxiosAdapter {
  const api = new URL(apiBase, window.location.origin);
  return async (config) => {
    let status = 200;
    const headers = new AxiosHeaders();
    let data: unknown;
    const url = new URL(config.url || "", window.location.origin);
    const response = (): AxiosResponse => ({
      data,
      status,
      statusText: String(status),
      headers,
      config,
    });
    try {
      if (
        url.origin !== api.origin ||
        !url.pathname.toLowerCase().startsWith(api.pathname.toLowerCase() + "/")
      )
        throw new DemoProblem(400, "La demo no permite conexiones externas.");
      const path = url.pathname.slice(api.pathname.length).toLowerCase(),
        method = (config.method || "get").toLowerCase();
      const params = new URLSearchParams(url.search);
      if (config.params instanceof URLSearchParams)
        config.params.forEach((v, k) => params.set(k, v));
      else
        for (const [key, value] of Object.entries(config.params || {}))
          if (value !== undefined && value !== null && value !== "")
            params.set(key, String(value));
      const body =
        typeof config.data === "string" ? JSON.parse(config.data) : config.data;
      const product = path.match(
          /^\/productos\/(\d+)(?:\/(ajustes-stock|movimientos-stock))?$/,
        ),
        order = path.match(/^\/pedidos\/(\d+)(?:\/([^/]+))?$/),
        client = path.match(/^\/clientes\/(\d+)$/);
      if (path === "/productos" && method === "get")
        data = store.listProducts();
      else if (path === "/productos/stock-bajo" && method === "get")
        data = store.lowStock();
      else if (path === "/productos" && method === "post") {
        data = store.saveProduct(body as CrearProducto);
        status = 201;
      } else if (product) {
        const id = Number(product[1]);
        if (product[2] === "ajustes-stock" && method === "post")
          data = store.adjust(id, body);
        else if (product[2] === "movimientos-stock" && method === "get") {
          store.product(id);
          params.set("productoId", String(id));
          data = store.listMovements(params);
        } else if (!product[2] && method === "get") data = store.product(id);
        else if (!product[2] && method === "put")
          data = store.saveProduct(body, id);
        else if (!product[2] && method === "delete")
          data = store.deleteProduct(id);
        else throw new DemoProblem(404, "Operación de producto no disponible.");
      } else if (path === "/clientes" && method === "get")
        data = store.listClients();
      else if (path === "/clientes" && method === "post") {
        data = store.saveClient(body as CrearCliente);
        status = 201;
      } else if (client) {
        const id = Number(client[1]);
        if (method === "get") data = store.client(id);
        else if (method === "put") data = store.saveClient(body, id);
        else if (method === "delete") data = store.deleteClient(id);
        else throw new DemoProblem(404, "Operación de cliente no disponible.");
      } else if (path === "/pedidos/borrador-ia" && method === "post")
        data = store.draft(body.texto, body.clienteId);
      else if (path === "/pedidos" && method === "get")
        data = store.listOrders(params);
      else if (path === "/pedidos" && method === "post") {
        data = store.createOrder(
          body as CrearPedido,
          config.headers.get("Idempotency-Key")?.toString(),
        );
        status = 201;
        headers.set("location", `${apiBase}/Pedidos/${data}`);
      } else if (order) {
        const id = Number(order[1]),
          action = order[2];
        store.order(id);
        if (!action && method === "get") data = store.order(id);
        else if (action === "historial" && method === "get")
          data = store.order(id).historial;
        else if (action === "pago" && method === "get")
          data = store.payment(id);
        else if (action === "simular-pago" && method === "post")
          data = store.pay(id);
        else if (action === "preferencia-pago" && method === "post") {
          if (store.order(id).estado !== "Pendiente")
            throw new DemoProblem(422, "El pedido no está pendiente.");
          data = {
            preferenceId: `demo-${id}`,
            initPoint: `${window.location.origin}/checkout-simulado`,
            sandboxInitPoint: null,
            mode: "simulated",
          };
        } else if (action === "comprobante" && method === "get") {
          data = new Blob(
            [receipt(store.order(id), store.payment(id)) as BlobPart],
            { type: "application/pdf" },
          );
          headers.set("content-type", "application/pdf");
        } else if (
          method === "put" &&
          ["confirmar", "preparar", "enviar", "entregar", "cancelar"].includes(
            action,
          )
        ) {
          data = store.transition(
            id,
            (
              {
                confirmar: "Confirmado",
                preparar: "EnPreparacion",
                enviar: "Enviado",
                entregar: "Entregado",
                cancelar: "Cancelado",
              } as Record<string, string>
            )[action],
          );
        } else throw new DemoProblem(404, "Operación de pedido no disponible.");
      } else if (path === "/movimientos-stock" && method === "get")
        data = store.listMovements(params);
      else if (
        ["/movimientos-stock/entrada", "/movimientos-stock/salida"].includes(
          path,
        ) &&
        method === "post"
      )
        data = store.adjust(body.productoId, {
          tipoMovimiento: path.endsWith("entrada") ? "Ingreso" : "AjusteManual",
          cantidad: path.endsWith("entrada") ? body.cantidad : -body.cantidad,
          motivo: body.motivo || "Movimiento manual de demostración",
        });
      else if (path === "/reportes/resumen" && method === "get")
        data = store.summary(params);
      else if (
        /^\/reportes\/(pedidos|movimientos-stock)\/exportar$/.test(path) &&
        method === "get"
      ) {
        const kind = path.split("/")[2],
          format = params.get("formato") || "csv";
        if (!["csv", "xlsx"].includes(format))
          throw new DemoProblem(400, "Formato inválido.");
        const rows = store.exportRows(kind, params),
          mime =
            format === "csv"
              ? "text/csv;charset=utf-8"
              : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
        data = new Blob(
          [(format === "csv" ? csv(rows) : xlsx(rows)) as BlobPart],
          { type: mime },
        );
        headers.set("content-type", mime);
        headers.set(
          "content-disposition",
          `attachment; filename="demo-${kind}.${format}"`,
        );
      } else
        throw new DemoProblem(
          404,
          "Esta operación no forma parte del showcase.",
        );
      return {
        ...response(),
        data: data instanceof Blob ? data : structuredClone(data),
      };
    } catch (error) {
      status = error instanceof DemoProblem ? error.status : 400;
      const message =
        error instanceof DemoProblem
          ? error.message
          : "La solicitud de demostración no es válida.";
      data = {
        type: "about:blank",
        title: message,
        detail: message,
        status,
        mensaje: message,
      };
      headers.set("content-type", "application/problem+json");
      throw new AxiosError(message, undefined, config, undefined, response());
    }
  };
}
