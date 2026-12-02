const {
  chromium,
} = require("../ComercioPedidos/frontend/node_modules/playwright");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const output =
  process.env.UX_OUTPUT || path.join(__dirname, "../.ux-artifacts");
fs.mkdirSync(output, { recursive: true });
const token = "test.payload.signature";
function fixtures() {
  return {
    products: [
      {
        id: 1,
        nombre: "Remera algodón",
        descripcion: "Producto de prueba",
        precio: 18500,
        stock: 8,
        stockMinimo: 2,
        version: "00000000-0000-0000-0000-000000000001",
        activo: true,
      },
      {
        id: 2,
        nombre: "Buzo oversize",
        descripcion: "Producto de prueba",
        precio: 35000,
        stock: 3,
        stockMinimo: 3,
        version: "00000000-0000-0000-0000-000000000002",
        activo: true,
      },
    ],
    clients: [
      {
        id: 1,
        nombre: "Cliente",
        apellido: "Demo",
        email: "demo@example.com",
        activo: true,
      },
    ],
    orders: [
      {
        id: 10,
        clienteId: 1,
        nombreCliente: "Cliente Demo",
        fecha: "2026-11-27T12:00:00Z",
        estado: "Pendiente",
        historial: [
          {
            id: 1,
            estadoAnterior: null,
            estadoNuevo: "Pendiente",
            fechaUtc: "2026-11-27T12:00:00Z",
            usuarioId: "operador-demo",
          },
        ],
        total: 18500,
        detalles: [
          {
            productoId: 1,
            nombreProducto: "Remera algodón",
            cantidad: 1,
            precioUnitario: 18500,
            subtotal: 18500,
          },
        ],
      },
    ],
    adjusts: 0,
    movements: [],
    failAdjust: false,
    creates: 0,
    keys: [],
    changes: 0,
    failCreate: false,
    forbid: false,
  };
}
async function mock(page, state) {
  await page.route("**/api/**", async (route) => {
    const request = route.request();
    const url = new URL(request.url());
    const method = request.method();
    const headers = {
      "Access-Control-Allow-Origin": "*",
      "Access-Control-Allow-Headers": "*",
      "Access-Control-Allow-Methods": "GET,POST,PUT,DELETE,OPTIONS",
    };
    const send = (status, body) =>
      route.fulfill({
        status,
        headers,
        contentType:
          status >= 400 ? "application/problem+json" : "application/json",
        body: JSON.stringify(body),
      });
    if (method === "OPTIONS") return route.fulfill({ status: 204, headers });
    if (request.headers().authorization !== `Bearer ${token}`)
      return send(401, {
        title: "Unauthorized",
        detail: "session missing",
        status: 401,
      });
    const resource = url.pathname.toLowerCase();
    if (state.forbid && resource.includes("pedidos"))
      return send(403, { title: "Forbidden", status: 403 });
    const paymentRoute = /\/pedidos\/(\d+)\/(pago|preferencia-pago|simular-pago|comprobante)$/.exec(resource);
    if(paymentRoute) {
      const id=Number(paymentRoute[1]);const operation=paymentRoute[2];state.payments??={};
      const current=state.payments[id]||{estadoPago:"Pendiente",mode:"simulated",pagoId:null,monto:state.orders.find(order=>order.id===id)?.total||18500,moneda:"ARS",fechaAcreditacionUtc:null,metodoPago:null,requiereRevision:false};
      if(operation==="pago") return send(200,current);
      if(operation==="preferencia-pago") {state.preferences=(state.preferences||0)+1;await new Promise(resolve=>setTimeout(resolve,250));return send(200,{preferenceId:`sim-pref-${id}`,initPoint:`/pedidos?checkout=simulado&pedidoId=${id}`,sandboxInitPoint:null,mode:"simulated"});}
      if(operation==="simular-pago") {state.simulations=(state.simulations||0)+1;await new Promise(resolve=>setTimeout(resolve,250));state.payments[id]={...current,estadoPago:"Aprobado",pagoId:`sim-payment-${id}`,metodoPago:"simulado"};const order=state.orders.find(order=>order.id===id);if(order){order.estado="Confirmado";order.historial.push({id:2,estadoAnterior:"Pendiente",estadoNuevo:"Confirmado",fechaUtc:"2026-11-30T12:00:00Z",usuarioId:"mercadopago:sim-payment"});}return send(200,state.payments[id]);}
      if(operation==="comprobante") {
        if(state.pdfUnauthorized) return send(401,{status:401,title:"Unauthorized"});
        return route.fulfill({status:200,headers:{...headers,"Content-Disposition":`attachment; filename="comprobante-pedido-${id}.pdf"`},contentType:"application/pdf",body:state.badPdf?"error html":"%PDF-1.4\nfixture\n%%EOF"});
      }
    }
    if (resource.startsWith("/api/reportes/")) {
      state.reportQueries ??= [];state.reportQueries.push(url.search);
      if(state.reportDenied) return send(403,{status:403,title:"Forbidden"});
      if(resource.endsWith("/resumen")) return send(200,{periodo:{desde:url.searchParams.get("desde"),hasta:url.searchParams.get("hasta")},totalFacturado:70000,ticketPromedio:35000,cantidadPedidos:6,tasaCancelacion:16.67,itemsStockBajo:1,pedidosPorEstado:[{estado:"Confirmado",cantidad:1,importe:40000},{estado:"Entregado",cantidad:1,importe:30000}],topProductos:[{productoId:1,nombre:"Remera algodón",unidadesVendidas:5,importe:50000,stockPromedio:8,rotacionStock:.625}]});
      if(resource.endsWith("/exportar")) {
        state.reportExports=(state.reportExports||0)+1;
        await new Promise(resolve=>setTimeout(resolve,250));
        if(state.failReportExport) return send(400,{status:400,title:"Filtro inválido",errors:{Hasta:["Reducí el rango de fechas."]}});
        const format=url.searchParams.get("formato");
        return route.fulfill({status:200,headers:{...headers,"Content-Disposition":`attachment; filename="reporte.${format}"`,"Access-Control-Expose-Headers":"Content-Disposition"},contentType:format==="xlsx" ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "text/csv; charset=utf-8",body:format==="xlsx" ? Buffer.from("PK\x03\x04fixture") : Buffer.from('\ufeff"Pedido","Fecha UTC"\r\n"1","2026-11-29T12:00:00Z"\r\n')});
      }
    }
    if (resource.endsWith("/borrador-ia") && method === "POST") {
      return send(200, {clienteId: 1, parserUtilizado: "fallback", warnings: [], totalEstimado: 37000,
        itemsResueltos: [{textoOriginal:"2 remeras",productoId:1,nombreProducto:"Remera algodón",cantidad:2,stockDisponible:8,precioUnitario:18500,subtotal:37000,estado:"ok",warnings:[],candidatos:[]}],
        itemsConAdvertencia: [{textoOriginal:"5 buzos",productoId:2,nombreProducto:"Buzo oversize",cantidad:5,stockDisponible:3,precioUnitario:35000,subtotal:175000,estado:"stock_insuficiente",warnings:["Stock insuficiente"],candidatos:[]}],itemsNoReconocidos: []});
    }
    if (resource.endsWith("/clientes")) return send(200, state.clients);
    if (resource.endsWith("/productos")) return send(200, state.products);

    if (resource.endsWith("/stock-bajo"))
      return send(
        200,
        state.products.filter((p) => p.activo && p.stock <= p.stockMinimo),
      );
    if (method === "POST" && resource.endsWith("/ajustes-stock")) {
      state.adjusts++;
      await new Promise((resolve) => setTimeout(resolve, 250));
      if (state.failAdjust)
        return send(409, {
          status: 409,
          detail: "El inventario cambió. Actualizá antes de ajustar.",
        });
      const id = Number(resource.split("/").at(-2));
      const product = state.products.find((p) => p.id === id);
      const body = request.postDataJSON();
      const previous = product.stock;
      product.stock += body.cantidad;
      state.movements.unshift({
        id: state.adjusts,
        productoId: id,
        nombreProducto: product.nombre,
        tipo: body.cantidad > 0 ? "Entrada" : "Salida",
        tipoMovimiento: body.tipoMovimiento,
        cantidad: Math.abs(body.cantidad),
        stockAnterior: previous,
        stockPosterior: product.stock,
        stockNuevo: product.stock,
        motivo: body.motivo,
        usuarioId: "operador-demo",
        fecha: new Date().toISOString(),
        fechaUtc: new Date().toISOString(),
        pedidoId: null,
      });
      return route.fulfill({ status: 204, headers });
    }
    if (resource.match(/\/productos\/\d+$/))
      return send(
        200,
        state.products.find((p) => p.id === Number(resource.split("/").at(-1))),
      );
    if (resource.includes("movimientos-stock")) {
      const all = resource.includes("/productos/")
        ? state.movements.filter(
            (m) => m.productoId === Number(resource.split("/").at(-2)),
          )
        : state.movements;
      return send(200, {
        items: all,
        pagina: 1,
        totalPaginas: all.length ? 1 : 0,
        totalRegistros: all.length,
      });
    }
    if (method === "POST" && resource.endsWith("/pedidos")) {
      state.creates++;
      state.keys.push(request.headers()["idempotency-key"]);
      await new Promise((resolve) => setTimeout(resolve, 250));
      if (state.failCreate === "unavailable") return send(503, {status:503, detail:"El servicio no está disponible. Reintentá."});
      if (state.failCreate)
        return send(400, {
          title: "Validation",
          status: 400,
          errors: { Cantidad: ["No puede superar el stock disponible."] },
        });
      const body = request.postDataJSON();
      const item = {
        id: 11,
        clienteId: body.clienteId,
        nombreCliente: "Cliente Demo",
        fecha: new Date().toISOString(),
        estado: "Pendiente",
        historial: [
          {
            id: 1,
            estadoAnterior: null,
            estadoNuevo: "Pendiente",
            fechaUtc: "2026-11-27T12:00:00Z",
            usuarioId: "operador-demo",
          },
        ],
        total: body.detalles.reduce(
          (sum, d) =>
            sum +
            state.products.find((p) => p.id === d.productoId).precio *
              d.cantidad,
          0,
        ),
        detalles: body.detalles.map((d) => ({
          ...d,
          nombreProducto: state.products.find((p) => p.id === d.productoId)
            .nombre,
          precioUnitario: state.products.find((p) => p.id === d.productoId)
            .precio,
          subtotal:
            state.products.find((p) => p.id === d.productoId).precio *
            d.cantidad,
        })),
      };
      state.orders.unshift(item);
      return send(201, 11);
    }
    if (method === "PUT" && resource.includes("/pedidos/")) {
      state.changes++;
      await new Promise((resolve) => setTimeout(resolve, 250));
      const id = Number(resource.split("/").at(-2));
      const order = state.orders.find((o) => o.id === id);
      const previous = order.estado;
      const action = resource.split("/").at(-1);
      order.estado = {
        cancelar: "Cancelado",
        confirmar: "Confirmado",
        preparar: "EnPreparacion",
        enviar: "Enviado",
        entregar: "Entregado",
      }[action];
      order.historial.push({
        id: order.historial.length + 1,
        estadoAnterior: previous,
        estadoNuevo: order.estado,
        fechaUtc: new Date().toISOString(),
        usuarioId: "operador-demo",
      });
      return route.fulfill({ status: 204, headers });
    }
    if (resource.match(/\/pedidos\/\d+$/))
      return send(
        200,
        state.orders.find((o) => o.id === Number(resource.split("/").at(-1))),
      );
    if (resource.endsWith("/pedidos")) {
      const all = state.orders.filter(
        (o) =>
          !url.searchParams.get("estado") ||
          o.estado === url.searchParams.get("estado"),
      );
      return send(200, {
        items: all,
        pagina: 1,
        tamanioPagina: 10,
        totalPaginas: all.length ? 1 : 0,
        totalRegistros: all.length,
      });
    }
    return send(404, { status: 404, title: "Not found" });
  });
}
async function stage3(browser) {
  const page = await browser.newPage({
    viewport: { width: 1440, height: 1000 },
  });
  const state = fixtures();
  const errors = [];
  page.on("pageerror", (error) => errors.push(error.message));
  page.on("console", (message) => {
    if (
      message.type() === "error" &&
      !message.text().startsWith("Failed to load resource:")
    )
      errors.push(message.text());
  });
  state.orders[0].estado = "Confirmado";
  state.orders[0].historial.push({
    id: 2,
    estadoAnterior: "Pendiente",
    estadoNuevo: "Confirmado",
    fechaUtc: "2026-11-27T12:01:00Z",
    usuarioId: "operador-demo",
  });
  await mock(page, state);
  await page.goto("http://127.0.0.1:4175/pedidos");
  await page
    .getByText("Sesión requerida o expirada", { exact: true })
    .waitFor();
  await page.getByLabel("Access token").fill(token);
  await page
    .getByRole("button", { name: "Usar token y recargar datos" })
    .click();
  await page
    .getByRole("button", { name: "Ver detalle", exact: true })
    .first()
    .click();
  await page
    .getByRole("button", { name: "Iniciar preparación", exact: true })
    .click();
  await page.getByRole("button", { name: "Confirmar", exact: true }).dblclick();
  await page.getByRole("dialog").waitFor({ state: "hidden" });
  assert.equal(state.changes, 1);
  await page
    .getByRole("button", { name: "Ver detalle", exact: true })
    .first()
    .click();
  const timeline = page.getByRole("region", { name: "Historial de estados" });
  await timeline.getByText("En preparación", { exact: true }).waitFor();
  await timeline
    .getByText("Responsable: operador-demo", { exact: true })
    .first()
    .waitFor();
  await page.screenshot({
    path: path.join(output, "web-etapa3-timeline.png"),
    fullPage: true,
  });
  await page
    .getByRole("button", { name: "Marcar como enviado", exact: true })
    .click();
  await page.getByRole("button", { name: "Confirmar", exact: true }).click();
  await page.getByRole("dialog").waitFor({ state: "hidden" });
  assert.equal(state.orders[0].estado, "Enviado");
  await page.getByRole("link", { name: "Productos", exact: true }).click();
  await page
    .getByRole("button", { name: "Inventario / historial", exact: true })
    .first()
    .click();
  const dialog = page.getByRole("dialog");
  await dialog.getByLabel("Tipo de movimiento").selectOption("AjusteManual");
  await dialog.getByLabel("Cantidad a sumar o restar").fill("-2");
  await dialog
    .getByRole("button", { name: "Registrar ajuste", exact: true })
    .click();
  assert.equal(state.adjusts, 0, "A reason must be mandatory");
  await dialog
    .getByLabel("Motivo obligatorio")
    .fill("Control de unidades dañadas");
  state.failAdjust = true;
  await dialog
    .getByRole("button", { name: "Registrar ajuste", exact: true })
    .click();
  await dialog
    .getByRole("alert")
    .filter({ hasText: "El inventario cambió" })
    .waitFor();
  assert.equal(state.products[0].stock, 8);
  state.failAdjust = false;
  await dialog
    .getByRole("button", { name: "Actualizar datos", exact: true })
    .click();
  await dialog
    .getByRole("button", { name: "Registrar ajuste", exact: true })
    .dblclick();
  await dialog
    .getByText("Ajuste registrado con trazabilidad.", { exact: true })
    .waitFor();
  await dialog.getByText("Stock 8 → 6", { exact: true }).waitFor();
  assert.equal(state.adjusts, 2, "Only one retry POST should execute");
  await page.screenshot({
    path: path.join(output, "web-etapa3-inventario.png"),
    fullPage: true,
  });
  assert.deepEqual(errors, []);
  await page.close();

  const native = await browser.newPage({
    viewport: { width: 390, height: 844 },
    isMobile: true,
    hasTouch: true,
  });
  const mobileState = fixtures();
  mobileState.products.push({
    id: 3,
    nombre: "Producto agotado",
    precio: 100,
    stock: 0,
    stockMinimo: 2,
    activo: true,
  });
  mobileState.orders[0].estado = "EnPreparacion";
  mobileState.orders[0].historial.push({
    id: 2,
    estadoAnterior: "Confirmado",
    estadoNuevo: "EnPreparacion",
    fechaUtc: "2026-11-27T12:01:00Z",
    usuarioId: "operador-demo",
  });
  native.on("pageerror", (error) => errors.push(error.message));
  native.on("console", (message) => {
    if (
      message.type() === "error" &&
      !message.text().startsWith("Failed to load resource:")
    )
      errors.push(message.text());
  });
  await mock(native, mobileState);
  await native.goto("http://localhost:8087");
  await native
    .getByText("Sesión requerida o expirada", { exact: true })
    .waitFor();
  await native.getByLabel("Access token").fill(token);
  await native.getByRole("button", { name: "Usar token", exact: true }).click();
  await native.getByText("Últimas unidades", { exact: true }).waitFor();
  await native.getByText("Sin stock", { exact: true }).waitFor();
  await native.getByRole("button", { name: "Armar pedido" }).click();
  await native
    .getByRole("button", { name: "Agregar Buzo oversize", exact: true })
    .click();
  await native.getByLabel("Cantidad de Buzo oversize").fill("99");
  assert.equal(
    await native.getByLabel("Cantidad de Buzo oversize").inputValue(),
    "1",
  );
  await native.getByLabel("Cantidad de Buzo oversize").fill("3");
  assert.equal(
    await native
      .getByRole("button", { name: "Agregar Buzo oversize", exact: true })
      .isDisabled(),
    true,
  );
  assert.equal(
    await native
      .getByRole("button", { name: "Agregar Producto agotado", exact: true })
      .isDisabled(),
    true,
  );
  await native
    .getByRole("button", { name: "Cerrar pedido", exact: true })
    .click();
  await native.getByRole("tab", { name: "Pedidos", exact: true }).click();
  await native
    .getByRole("button", { name: "En preparación", exact: true })
    .click();
  await native
    .getByRole("button", { name: "Ver pedido 10", exact: true })
    .click();
  await native
    .getByRole("button", { name: "Actualizar seguimiento", exact: true })
    .click();
  await native.getByText("Historial de estados", { exact: true }).waitFor();
  await native.screenshot({
    path: path.join(output, "mobile-etapa3-seguimiento.png"),
    fullPage: true,
  });
  await native
    .getByRole("button", { name: "Marcar como enviado", exact: true })
    .click();
  await native
    .getByRole("button", { name: "Sí, continuar", exact: true })
    .dblclick();
  await native
    .getByRole("button", { name: "Ver pedido 10", exact: true })
    .waitFor({ state: "hidden" });
  assert.equal(mobileState.changes, 1);
  assert.equal(mobileState.orders[0].estado, "Enviado");
  assert.deepEqual(errors, []);
  await native.close();
  console.log(
    "PASS Stage 3: preparation/shipping, timeline, audited adjustment, conflict recovery, availability and quantity limits on Expo.",
  );
}
async function web(browser) {
  const page = await browser.newPage({
    viewport: { width: 1440, height: 1000 },
  });
  const state = fixtures();
  const errors = [];
  page.on("pageerror", (e) => errors.push(e.message));
  page.on("console", (message) => {
    if (
      message.type() === "error" &&
      !message.text().startsWith("Failed to load resource:")
    )
      errors.push(message.text());
  });
  await mock(page, state);
  await page.goto("http://127.0.0.1:4175/pedidos");
  await page
    .getByText("Sesión requerida o expirada", { exact: true })
    .waitFor();
  await page.getByLabel("Access token").fill(token);
  await page
    .getByRole("button", { name: "Usar token y recargar datos" })
    .click();
  await page
    .getByRole("button", { name: "Ver detalle", exact: true })
    .first()
    .waitFor();
  await page.screenshot({
    path: path.join(output, "web-pedidos.png"),
    fullPage: true,
  });
  await page.getByRole("button", { name: "Nuevo pedido", exact: true }).click();
  const dialog = page.getByRole("dialog");
  await dialog.getByLabel("Cliente", { exact: true }).selectOption("1");
  await dialog.getByLabel("Producto", { exact: true }).selectOption("1");
  state.failCreate = true;
  await dialog
    .getByRole("button", { name: "Crear pedido", exact: true })
    .click();
  await dialog
    .getByText("Cantidad: No puede superar el stock disponible.", {
      exact: true,
    })
    .waitFor();
  state.failCreate = false;
  const before = state.creates;
  await dialog
    .getByRole("button", { name: "Crear pedido", exact: true })
    .dblclick();
  await dialog.waitFor({ state: "hidden" });
  assert.equal(state.creates - before, 1, "Web duplicated POST");
  await page
    .getByRole("button", { name: "Ver detalle", exact: true })
    .first()
    .click();
  await page
    .getByRole("button", { name: "Cancelar pedido", exact: true })
    .click();
  await page
    .getByRole("dialog")
    .getByRole("button", { name: "Volver", exact: true })
    .click();
  assert.equal(state.changes, 0, "Cancel executed before confirmation");
  await page
    .getByRole("button", { name: "Cancelar pedido", exact: true })
    .click();
  await page
    .getByRole("dialog")
    .getByRole("button", { name: "Confirmar", exact: true })
    .dblclick();
  await page.getByRole("dialog").waitFor({ state: "hidden" });
  assert.equal(state.changes, 1, "Web duplicated state change");
  state.forbid = true;
  await page.getByRole("button", { name: "Actualizar", exact: true }).click();
  await page.getByText("Acceso restringido", { exact: true }).waitFor();
  assert.equal(
    await page
      .getByRole("button", { name: "Nuevo pedido", exact: true })
      .count(),
    1,
    "403 blocked whole app",
  );
  await page.screenshot({
    path: path.join(output, "web-403.png"),
    fullPage: true,
  });
  state.forbid = false;
  await page.getByRole("button", { name: "Ocultar aviso" }).click();
  await page.getByRole("button", { name: "Actualizar", exact: true }).click();
  await page
    .getByRole("button", { name: "Ver detalle", exact: true })
    .first()
    .waitFor();
  await page.setViewportSize({ width: 390, height: 844 });
  await page.screenshot({
    path: path.join(output, "web-responsive.png"),
    fullPage: true,
  });
  assert.ok(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
    "Web overflows",
  );
  assert.deepEqual(errors, []);
  await page.close();
  console.log(
    "PASS Web: 401 recovery, validation fields, single POST/PUT, destructive confirmation, 403 banner, mobile width.",
  );
}
async function mobile(browser) {
  const page = await browser.newPage({
    viewport: { width: 390, height: 844 },
    isMobile: true,
    hasTouch: true,
  });
  const state = fixtures();
  const errors = [];
  page.on("pageerror", (e) => errors.push(e.message));
  page.on("console", (message) => {
    if (
      message.type() === "error" &&
      !message.text().startsWith("Failed to load resource:")
    )
      errors.push(message.text());
  });
  await mock(page, state);
  await page.goto("http://localhost:8087");
  await page
    .getByText("Sesión requerida o expirada", { exact: true })
    .waitFor();
  await page.getByLabel("Access token").fill(token);
  await page.getByRole("button", { name: "Usar token", exact: true }).click();
  await page.getByText("Remera algodón", { exact: true }).first().waitFor();
  await page.getByRole("button", { name: "Armar pedido" }).click();
  await page.getByRole("radio", { name: "Cliente Demo" }).click();
  await page
    .getByRole("button", { name: "Agregar Remera algodón", exact: true })
    .click();
  await page
    .getByRole("button", { name: "Agregar Remera algodón", exact: true })
    .click();
  await page
    .getByRole("button", { name: "Quitar Remera algodón", exact: true })
    .click();
  assert.equal(
    await page.getByLabel("Cantidad de Remera algodón").inputValue(),
    "1",
  );
  await page.screenshot({
    path: path.join(output, "mobile-carrito.png"),
    fullPage: true,
  });
  await page
    .getByRole("button", { name: "Crear pedido", exact: true })
    .dblclick();
  await page.getByText("Pedido #11 creado.", { exact: true }).waitFor();
  assert.equal(state.creates, 1, "Mobile duplicated POST");
  await page.getByRole("tab", { name: "Pedidos", exact: true }).click();
  await page
    .getByRole("button", { name: "Ver pedido 11", exact: true })
    .waitFor();
  await page
    .getByRole("button", { name: "Ver pedido 11", exact: true })
    .click();
  await page
    .getByRole("button", { name: "Actualizar seguimiento", exact: true })
    .click();
  await page.getByText("Cliente Demo", { exact: true }).first().waitFor();
  await page.screenshot({
    path: path.join(output, "mobile-detalle.png"),
    fullPage: true,
  });
  await page.getByRole("button", { name: "Volver a pedidos" }).click();
  state.forbid = true;
  await page.getByRole("button", { name: "Pendientes", exact: true }).click();
  await page.getByText("Acceso restringido", { exact: true }).waitFor();
  await page.getByRole("tab", { name: "Productos", exact: true }).click();
  await page.getByText("Remera algodón", { exact: true }).first().waitFor();
  state.forbid = false;
  await page.getByRole("button", { name: "Ocultar aviso" }).click();
  await page.getByRole("tab", { name: "Pedidos", exact: true }).click();
  // A retry recovers the denied resource; other tabs remained usable.
  const retry = page.getByRole("button", { name: "Reintentar", exact: true });
  if (await retry.count()) await retry.click();
  await page
    .getByRole("button", { name: "Ver pedido 11", exact: true })
    .waitFor();
  await page.getByRole("button", { name: "Entregados", exact: true }).click();
  await page
    .getByText("Aún no tenés pedidos en esta vista", { exact: true })
    .waitFor();
  assert.deepEqual(errors, []);
  await page.close();
  console.log(
    "PASS Expo Web: 401 recovery, quantity stepper, sticky checkout, single POST, navigation and detail refresh.",
  );
}

async function stage4(browser) {
  for (const mobile of [false, true]) {
    const page = await browser.newPage({viewport: mobile ? {width:390,height:844} : {width:1440,height:1080}});
    const state = fixtures();await mock(page,state);
    await page.goto(mobile ? "http://localhost:8087" : "http://localhost:4175/pedidos");
    await page.getByLabel("Access token").fill(token);
    await page.getByRole("button",{name:mobile ? "Usar token" : "Usar token y recargar datos",exact:true}).click();
    await page.getByRole("button",{name:mobile ? "Pedido rápido por texto" : "Crear pedido con asistente",exact:true}).click();
    if(mobile) await page.getByRole("button",{name:"Cliente Demo",exact:true}).click();
    else await page.getByLabel("Cliente del borrador",{exact:true}).selectOption("1");
    await page.getByLabel("Mensaje del cliente",{exact:true}).fill("2 remeras y 5 buzos");
    await page.getByText("Modo Pruebas / Preview",{exact:true}).waitFor();
    await page.getByText(/Función experimental en modo de pruebas/).waitFor();
    assert.equal(await page.locator("textarea").getAttribute("maxlength"), "400");
    await page.getByRole("button",{name:"Generar borrador",exact:true}).click();
    const transfer=page.getByRole("button",{name:mobile ? "Revisar en carrito" : "Revisar en checkout",exact:true});
    await page.getByText("Stock insuficiente: hay 3 disponibles",{exact:true}).waitFor();
    assert.equal(await transfer.isDisabled(),true);
    assert.equal(state.creates,0,"Draft must not create order");
    await page.getByLabel("Cantidad del ítem 2",{exact:true}).fill("2");
    assert.equal(await transfer.isEnabled(),true);
    await page.screenshot({path:path.join(output,mobile ? "mobile-asistente.png" : "web-asistente.png"),fullPage:true});
    await transfer.click();
    if(mobile) await page.getByRole("button",{name:"Crear pedido",exact:true}).click();
    else {
      // A transient failure must keep the same idempotency key for an unchanged retry.
      state.failCreate="unavailable";
      await page.getByRole("button",{name:"Crear pedido",exact:true}).click();
      await page.getByRole("button",{name:"Crear pedido",exact:true}).waitFor();
      state.failCreate=false;
      await page.getByRole("button",{name:"Crear pedido",exact:true}).click();
    }
    await page.getByText(mobile ? "Pedido #11 creado." : "Pedido creado. El stock fue actualizado.",{exact:true}).waitFor();
    assert.ok(state.keys[0],"Missing Idempotency-Key");
    if(!mobile) assert.equal(state.keys[0],state.keys[1],"Retry rotated key");
    await page.close();
  }
  console.log("PASS Stage4: draft preview, stock warnings, quantity correction, reviewed checkout, bearer and idempotent retry on Web/Expo.");
}

async function stage5(browser) {
  const page=await browser.newPage({viewport:{width:1440,height:1080},acceptDownloads:true});
  const state=fixtures();const errors=[];page.on("pageerror",e=>errors.push(e.message));await mock(page,state);
  await page.goto("http://localhost:4175/reportes");await page.getByLabel("Access token").fill(token);await page.getByRole("button",{name:"Usar token y recargar datos",exact:true}).click();
  await page.getByRole("heading",{name:"Total facturado",exact:true}).waitFor();
  assert.equal(await page.getByRole("region",{name:"Indicadores operativos"}).getByRole("article").count(),5);
  await page.getByLabel("Rango de fechas",{exact:true}).selectOption("7");
  await page.getByRole("heading",{name:"Top 5 productos vendidos",exact:true}).waitFor();
  await page.getByLabel("Estado del reporte",{exact:true}).selectOption("Confirmado");await page.getByRole("button",{name:"Aplicar filtros",exact:true}).click();await page.getByRole("heading",{name:"Total facturado",exact:true}).waitFor();
  assert.ok(state.reportQueries.at(-1).includes("estado=Confirmado"));
  for(const name of ["Exportar Pedidos CSV","Exportar Pedidos Excel","Exportar Movimientos de Stock CSV","Exportar Movimientos de Stock Excel"]) {
    const waiting=page.waitForEvent("download");await page.getByRole("button",{name,exact:true}).click();const download=await waiting;assert.match(download.suggestedFilename(),/reporte\.(csv|xlsx)$/);assert.equal(await download.failure(),null);
    await page.getByRole("button",{name,exact:true}).waitFor();
  }
  assert.equal(state.reportExports,4);
  state.failReportExport=true;await page.getByRole("button",{name:"Exportar Pedidos CSV",exact:true}).dblclick();await page.getByText("Hasta: Reducí el rango de fechas.",{exact:true}).waitFor();assert.equal(state.reportExports,5,"Double click created two downloads");state.failReportExport=false;
  await page.getByLabel("Desde",{exact:true}).fill("2026-12-01");await page.getByLabel("Hasta",{exact:true}).fill("2026-11-01");const before=state.reportQueries.length;await page.getByRole("button",{name:"Aplicar filtros",exact:true}).click();await page.getByText("La fecha desde no puede ser posterior a hasta.",{exact:true}).waitFor();assert.equal(state.reportQueries.length,before);
  await page.getByLabel("Rango de fechas",{exact:true}).selectOption("30");await page.getByRole("heading",{name:"Total facturado",exact:true}).waitFor();
  await page.screenshot({path:path.join(output,"web-reportes.png"),fullPage:true});
  await page.setViewportSize({width:390,height:844});assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1),"Report page overflows mobile width");
  state.reportDenied=true;await page.getByRole("button",{name:"Actualizar métricas",exact:true}).click();await page.getByText("Acceso restringido",{exact:true}).waitFor();assert.equal(await page.getByRole("button",{name:"Exportar Pedidos CSV",exact:true}).count(),0);
  assert.deepEqual(errors,[]);await page.close();console.log("PASS Stage5: KPI dashboard, UTC quick ranges, applied filters, four downloads, blob ProblemDetails, double-click guard, invalid dates, 403 and responsive width.");
}

async function stage6(browser) {
 for(const mobile of [false,true]) {
  const page=await browser.newPage({viewport:mobile?{width:390,height:844}:{width:1440,height:1080},acceptDownloads:true});const state=fixtures();await mock(page,state);
  await page.goto(mobile?"http://localhost:8087":"http://localhost:4175/pedidos");await page.getByLabel("Access token").fill(token);await page.getByRole("button",{name:mobile?"Usar token":"Usar token y recargar datos",exact:true}).click();
  if(mobile) await page.getByRole("tab",{name:"Pedidos",exact:true}).click();
  await page.getByRole("button",{name:mobile?"Ver pedido 10":"Ver detalle",exact:true}).first().click();
  await page.getByRole("button",{name:mobile?"Pagar ahora":"Pagar con Mercado Pago",exact:true}).click();
  await page.getByText(mobile?"Checkout de prueba listo. Usá Simular acreditación; no hay cobro real.":"Checkout de prueba preparado. Usá Simular acreditación webhook; no se realizará ningún cobro real.",{exact:true}).waitFor();assert.equal(state.preferences,1);
  await page.getByRole("button",{name:"Simular acreditación webhook",exact:true}).dblclick();await page.getByText("Aprobado",{exact:true}).waitFor();assert.equal(state.simulations,1);
  const downloadPromise=page.waitForEvent("download");await page.getByRole("button",{name:mobile?"Descargar comprobante":"Descargar comprobante (PDF)",exact:true}).click();const download=await downloadPromise;assert.match(download.suggestedFilename(),/comprobante-pedido-10\.pdf$/);assert.equal(await download.failure(),null);
  state.badPdf=true;await page.getByRole("button",{name:mobile?"Descargar comprobante":"Descargar comprobante (PDF)",exact:true}).click();await page.getByText("La API no devolvió un comprobante PDF válido.",{exact:true}).waitFor();state.badPdf=false;
  await page.screenshot({path:path.join(output,mobile?"mobile-pagos.png":"web-pagos.png"),fullPage:true});
  state.pdfUnauthorized=true;await page.getByRole("button",{name:mobile?"Descargar comprobante":"Descargar comprobante (PDF)",exact:true}).click();await page.getByText("Sesión requerida o expirada",{exact:true}).waitFor();await page.close();
 }
 console.log("PASS Stage6: Web/Expo simulated checkout, single signed-simulation request, refreshed approved badge/order, authenticated PDF download, malformed PDF rejection and expired session.");
}
(async () => {
  const browser = await chromium.launch({ channel: "chrome", headless: true });
  try {
    if(process.env.UX_ONLY === "payments") {await stage6(browser);return;}
    await web(browser);
    await mobile(browser);
    await stage3(browser);
    await stage4(browser);
    await stage5(browser);
    await stage6(browser);
  } finally {
    await browser.close();
  }
})().catch((error) => {
  console.error(error);
  process.exit(1);
});
