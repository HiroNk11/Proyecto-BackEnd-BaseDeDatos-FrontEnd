const {
  chromium,
} = require("../ComercioPedidos/frontend/node_modules/playwright");
const AxeBuilder =
  require("../ComercioPedidos/frontend/node_modules/@axe-core/playwright").default;
const fs = require("node:fs");
const path = require("node:path");
const assert = require("node:assert/strict");
const base = process.env.UI_WEB_URL || "http://127.0.0.1:4175";
const api = process.env.UI_API_URL || "http://localhost:5272/api";
const token = process.env.COMERCIO_UI_TOKEN;
assert(
  ["localhost", "127.0.0.1"].includes(new URL(api).hostname),
  "Capture seeding requires a loopback API",
);
assert(
  token && process.env.COMERCIO_UI_ALLOW_SEED === "1",
  "Provide an ephemeral local token and explicit isolated-seed opt-in",
);
const capture = process.env.UI_CAPTURE === "1";
const output = path.join(__dirname, "../.ux-artifacts/ui-polish");
fs.mkdirSync(output, { recursive: true });
const audits = [];
const consoleErrors = [];
async function request(route, method = "GET", body) {
  const response = await fetch(api + route, {
    method,
    headers: {
      Authorization: "Bearer " + token,
      ...(body ? { "Content-Type": "application/json" } : {}),
    },
    body: body ? JSON.stringify(body) : undefined,
  });
  const text = await response.text();
  assert(
    response.ok,
    method + " " + route + " HTTP " + response.status + " " + text,
  );
  return text ? JSON.parse(text) : null;
}
async function seed() {
  let products = await request("/productos");
  let clients = await request("/clientes");
  for (const [nombre, precio, stock] of [
    ["Pantalón denim azul 42", 36500, 40],
    ["Camisa oxford blanca M", 38900, 20],
    ["Remera blanca S", 18500, 30],
    ["Buzo verde XL", 42900, 15],
  ])
    if (!products.some((p) => p.nombre === nombre))
      await request("/productos", "POST", {
        nombre,
        precio,
        stock,
        stockMinimo: 3,
        activo: true,
        descripcion: "Colección esencial · referencia de catálogo",
        motivoStock: "Ingreso inicial para demostración local",
      });
  for (const [nombre, apellido] of [
    ["Lucía", "Ramos"],
    ["Tomás", "Medina"],
    ["Valentina", "Paz"],
  ])
    if (!clients.some((c) => c.nombre === nombre))
      await request("/clientes", "POST", {
        nombre,
        apellido,
        email:
          nombre.toLowerCase().replace("í", "i").replace("á", "a") +
          "@example.invalid",
        activo: true,
      });
  products = await request("/productos");
  clients = await request("/clientes");
  const hoodie = products.find((p) => p.nombre === "Buzo gris M");
  if (hoodie.stock === 2) {
    await request(`/productos/${hoodie.id}/ajustes-stock`, "POST", {
      tipoMovimiento: "Ingreso",
      cantidad: 4,
      motivo: "Recepción de proveedor · lote de demostración",
    });
    await request(`/productos/${hoodie.id}/ajustes-stock`, "POST", {
      tipoMovimiento: "AjusteManual",
      cantidad: -5,
      motivo: "Recuento físico de inventario · demostración",
    });
  }
  const tshirt = products.find((p) => p.nombre === "Remera negra L");
  const denim = products.find((p) => p.nombre === "Pantalón denim azul 42");
  const orders = {};
  const states = [
    ["pending", []],
    ["confirmed", ["confirmar"]],
    ["preparing", ["confirmar", "preparar"]],
    ["shipped", ["confirmar", "preparar", "enviar"]],
    ["delivered", ["confirmar", "preparar", "enviar", "entregar"]],
    ["cancelled", ["cancelar"]],
  ];
  for (let index = 0; index < states.length; index++) {
    const [name, actions] = states[index];
    const id = await request("/pedidos", "POST", {
      clienteId: clients[index % clients.length].id,
      detalles: [
        { productoId: tshirt.id, cantidad: 2 },
        { productoId: denim.id, cantidad: 1 },
      ],
    });
    for (const action of actions)
      await request(`/pedidos/${id}/${action}`, "PUT");
    orders[name] = id;
  }
  await request(`/pedidos/${orders.pending}/preferencia-pago`, "POST");
  return {
    products: await request("/productos"),
    clients,
    orders,
    hoodie,
    tshirt,
    denim,
  };
}
async function signIn(page) {
  await page.goto(base, { waitUntil: "networkidle" });
  const summary = page.getByText("Acceso de desarrollo", { exact: true });
  const details = page.locator("details.development-session");
  if (!((await details.getAttribute("open")) !== null)) await summary.click();
  await page.getByLabel("Access token", { exact: true }).fill(token);
  await page
    .getByRole("button", { name: "Usar token y recargar datos", exact: true })
    .click();
  await page
    .getByRole("alert")
    .filter({ hasText: "Sesión requerida o expirada" })
    .waitFor({ state: "hidden" });
  if ((await details.getAttribute("open")) !== null) await summary.click();
  await page
    .getByLabel("Rol activo", { exact: true })
    .filter({ hasText: "Admin" })
    .waitFor();
}
async function navigate(page, label) {
  await page
    .locator(".sidebar-nav")
    .getByRole("link", { name: label, exact: true })
    .click();
  await page.waitForLoadState("networkidle");
}
async function audit(page, label) {
  await page.evaluate(() => document.fonts.ready);
  const result = await new AxeBuilder({ page })
    .withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa"])
    .analyze();
  audits.push({
    label,
    violations: result.violations.map((v) => ({
      id: v.id,
      impact: v.impact,
      nodes: v.nodes.map((n) => ({
        target: n.target,
        summary: n.failureSummary,
      })),
    })),
  });
}
async function shot(page, name) {
  await page.evaluate(() => {
    if (document.activeElement instanceof HTMLElement)
      document.activeElement.blur();
  });
  await page.evaluate(() => document.fonts.ready);
  await page.screenshot({
    path: path.join(
      capture ? path.join(__dirname, "../docs/screenshots") : output,
      name,
    ),
  });
}
async function close(page) {
  await page
    .getByRole("button", { name: "Cerrar ventana", exact: true })
    .click();
}
(async () => {
  const datasetFile = path.join(output, "dataset.json");
  const data = fs.existsSync(datasetFile)
    ? JSON.parse(fs.readFileSync(datasetFile, "utf8"))
    : await seed();
  fs.writeFileSync(datasetFile, JSON.stringify(data));
  const browser = await chromium.launch({ channel: "chrome", headless: true });
  try {
    const context = await browser.newContext({
      viewport: { width: 1440, height: 1080 },
      deviceScaleFactor: 1,
      locale: "es-AR",
      timezoneId: "UTC",
      reducedMotion: "reduce",
    });
    const page = await context.newPage();
    page.on("pageerror", (e) => consoleErrors.push(e.message));
    await signIn(page);
    await navigate(page, "Productos");
    await page.getByRole("row", { name: /Buzo gris M/ }).waitFor();
    await audit(page, "catalog-light");
    await shot(page, "05-catalog-stock-availability.png");
    await page
      .getByRole("row", { name: /Buzo gris M/ })
      .getByRole("button", { name: "Inventario / historial", exact: true })
      .click();
    await page
      .getByRole("heading", { name: "Ingreso o ajuste manual", exact: true })
      .waitFor();
    await page
      .getByLabel("Cantidad a sumar o restar", { exact: true })
      .fill("10");
    await page
      .getByLabel("Motivo obligatorio", { exact: true })
      .fill("Reposición de proveedor · próximo ingreso");
    await audit(page, "inventory-light");
    await shot(page, "04-inventory-stock-movements.png");
    await close(page);
    await navigate(page, "Pedidos");
    await page
      .getByRole("button", { name: "Nuevo pedido", exact: true })
      .click();
    await page
      .getByLabel("Cliente", { exact: true })
      .selectOption(String(data.clients[1].id));
    await page
      .getByLabel("Producto", { exact: true })
      .nth(0)
      .selectOption(String(data.tshirt.id));
    await page
      .getByRole("button", { name: "Agregar producto", exact: true })
      .click();
    await page
      .getByLabel("Producto", { exact: true })
      .nth(1)
      .selectOption(String(data.denim.id));
    await audit(page, "checkout-light");
    await shot(page, "01-catalog-and-order-flow.png");
    await close(page);
    await audit(page, "orders-light");
    await shot(page, "02-orders-management-filters.png");
    await page
      .getByRole("row")
      .filter({ hasText: "#" + data.orders.preparing })
      .getByRole("button", { name: "Ver detalle", exact: true })
      .click();
    await page
      .getByRole("heading", { name: "Historial de estados", exact: true })
      .waitFor();
    await page
      .getByText("Responsable: ui-polish", { exact: true })
      .first()
      .waitFor();
    await audit(page, "timeline-light");
    await shot(page, "03-order-status-timeline.png");
    await close(page);
    await page
      .getByRole("row")
      .filter({ hasText: "#" + data.orders.pending })
      .getByRole("button", { name: "Ver detalle", exact: true })
      .click();
    await page
      .getByRole("button", {
        name: "Simular acreditación webhook",
        exact: true,
      })
      .waitFor();
    await audit(page, "payments-light");
    await shot(page, "07-payments-and-receipts.png");
    await close(page);
    await page
      .getByRole("button", { name: "Crear pedido con asistente", exact: true })
      .click();
    await page
      .getByLabel("Cliente del borrador", { exact: true })
      .selectOption(String(data.clients[1].id));
    await page
      .getByLabel("Mensaje del cliente", { exact: true })
      .fill("Necesito 3 remeras negras talle L y 5 buzos grises M");
    await page
      .getByRole("button", { name: "Generar borrador", exact: true })
      .click();
    await page
      .getByText(/Stock insuficiente/)
      .first()
      .waitFor();
    await audit(page, "copilot-light");
    await shot(page, "05-ai-order-drafting.png");
    await close(page);
    await navigate(page, "Reportes");
    await page
      .getByRole("heading", { name: "Total facturado", exact: true })
      .waitFor();
    await audit(page, "reports-light");
    await shot(page, "06-operational-reports.png");
    await page
      .getByRole("button", { name: "Activar tema oscuro", exact: true })
      .click();
    await audit(page, "reports-dark");
    await shot(page, "08-dark-operational-reports.png");
    await navigate(page, "Productos");
    await audit(page, "catalog-dark");
    await page
      .getByRole("row", { name: /Buzo gris M/ })
      .getByRole("button", { name: "Inventario / historial", exact: true })
      .click();
    await page
      .getByRole("heading", { name: "Ingreso o ajuste manual", exact: true })
      .waitFor();
    await audit(page, "inventory-dark");
    await close(page);
    await navigate(page, "Pedidos");
    await audit(page, "orders-dark");
    await page
      .getByRole("button", { name: "Nuevo pedido", exact: true })
      .click();
    await page
      .getByLabel("Cliente", { exact: true })
      .selectOption(String(data.clients[1].id));
    await page
      .getByLabel("Producto", { exact: true })
      .first()
      .selectOption(String(data.tshirt.id));
    await audit(page, "checkout-dark");
    await close(page);
    await page
      .getByRole("row")
      .filter({ hasText: "#" + data.orders.preparing })
      .getByRole("button", { name: "Ver detalle", exact: true })
      .click();
    await page
      .getByRole("heading", { name: "Historial de estados", exact: true })
      .waitFor();
    await audit(page, "timeline-dark");
    await close(page);
    await page
      .getByRole("row")
      .filter({ hasText: "#" + data.orders.pending })
      .getByRole("button", { name: "Ver detalle", exact: true })
      .click();
    await page
      .getByRole("button", {
        name: "Simular acreditación webhook",
        exact: true,
      })
      .waitFor();
    await audit(page, "payments-dark");
    await close(page);
    await page
      .getByRole("button", { name: "Crear pedido con asistente", exact: true })
      .click();
    await page
      .getByLabel("Cliente del borrador", { exact: true })
      .selectOption(String(data.clients[1].id));
    await page
      .getByLabel("Mensaje del cliente", { exact: true })
      .fill("Necesito 3 remeras negras talle L y 5 buzos grises M");
    await page
      .getByRole("button", { name: "Generar borrador", exact: true })
      .click();
    await page
      .getByText(/Stock insuficiente/)
      .first()
      .waitFor();
    await audit(page, "copilot-dark");
    await shot(page, "09-dark-ai-copilot.png");
    await close(page);
    await page.reload({ waitUntil: "networkidle" });
    assert.equal(
      await page.evaluate(() => localStorage.getItem("cp-theme")),
      "dark",
    );
    assert.equal(await page.locator("html").getAttribute("data-theme"), "dark");
    for (const theme of ["light", "dark"]) {
      await page.setViewportSize({ width: 390, height: 844 });
      await page.evaluate((theme) => {
        localStorage.setItem("cp-theme", theme);
        document.documentElement.dataset.theme = theme;
      }, theme);
      await signIn(page);
      await navigate(page, "Productos");
      await audit(page, "responsive-" + theme);
      assert(
        await page.evaluate(
          () => document.documentElement.scrollWidth <= innerWidth,
        ),
        "Horizontal overflow",
      );
    }
    await context.close();
  } finally {
    await browser.close();
    fs.writeFileSync(
      path.join(output, "accessibility.json"),
      JSON.stringify({ audits, consoleErrors }, null, 2),
    );
  }
  console.log(
    JSON.stringify(
      {
        audits: audits.map((a) => ({
          label: a.label,
          violations: a.violations.length,
        })),
        consoleErrors,
      },
      null,
      2,
    ),
  );
  assert(
    audits.every((a) => a.violations.length === 0),
    "Accessibility violations: inspect ignored report",
  );
  assert.equal(consoleErrors.length, 0);
})().catch((error) => {
  console.error(error.message);
  process.exitCode = 1;
});
