const {
  chromium,
} = require("../ComercioPedidos/frontend/node_modules/playwright");
const assert = require("node:assert/strict"),
  fs = require("node:fs"),
  path = require("node:path");
const base = process.env.UI_WEB_URL || "http://127.0.0.1:4188";
const output = path.join(__dirname, "../.ux-artifacts/showcase");
fs.mkdirSync(output, { recursive: true });
(async () => {
  const browser = await chromium.launch({ channel: process.env.PLAYWRIGHT_CHANNEL || (process.env.CI ? undefined : "chrome"), headless: true });
  try {
    const context = await browser.newContext({
        viewport: { width: 1440, height: 1080 },
        deviceScaleFactor: 1,
      }),
      page = await context.newPage();
    const apiRequests = [],
      errors = [];
    page.on("pageerror", (e) => errors.push(e.message));
    page.on("request", (r) => {
      if (/\/api(?:\/|$)/.test(new URL(r.url()).pathname))
        apiRequests.push(r.url());
    });
    const nav = async (name) => {
      await page
        .locator(".sidebar-nav")
        .getByRole("link", { name, exact: true })
        .click();
      await page.waitForLoadState("networkidle");
    };
    const close = () =>
      page.getByRole("button", { name: "Cerrar ventana", exact: true }).click();
    const row = (id) => page.getByRole("row").filter({ hasText: "#" + id });
    await page.goto(base, { waitUntil: "networkidle" });
    await page.getByLabel("Modo demostración", { exact: true }).waitFor();
    await nav("Reportes");
    assert.match(
      await page.locator(".report-kpi").first().innerText(),
      /147\.000/,
    );
    for (const [label, name] of [
      ["Exportar Pedidos CSV", "orders.csv"],
      ["Exportar Pedidos Excel", "orders.xlsx"],
      ["Exportar Movimientos de Stock CSV", "movements.csv"],
      ["Exportar Movimientos de Stock Excel", "movements.xlsx"],
    ]) {
      const download = page.waitForEvent("download");
      await page.getByRole("button", { name: label, exact: true }).click();
      const file = await download;
      assert.equal(await file.failure(), null);
      await file.saveAs(path.join(output, name));
      const bytes = fs.readFileSync(path.join(output, name));
      if (name.endsWith("csv"))
        assert.deepEqual([...bytes.subarray(0, 3)], [239, 187, 191]);
      else assert.equal(bytes.readUInt32LE(), 0x04034b50);
    }
    await nav("Pedidos");
    await page
      .getByRole("button", { name: "Crear pedido con asistente", exact: true })
      .click();
    await page
      .getByLabel("Cliente del borrador", { exact: true })
      .selectOption("1");
    await page.getByText("Modo Pruebas / Preview", { exact: true }).waitFor();
    assert.equal(
      await page.locator("textarea").getAttribute("maxlength"),
      "400",
    );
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
    assert(
      await page
        .getByRole("button", { name: "Revisar en checkout", exact: true })
        .isDisabled(),
    );
    await close();
    await nav("Productos");
    const tshirt = page.getByRole("row", { name: /Remera negra L/ });
    assert.match(await tshirt.innerText(), /15/);
    await nav("Pedidos");
    await page
      .getByRole("button", { name: "Crear pedido con asistente", exact: true })
      .click();
    await page
      .getByLabel("Cliente del borrador", { exact: true })
      .selectOption("1");
    await page
      .getByLabel("Mensaje del cliente", { exact: true })
      .fill("Necesito 2 remeras negras talle L");
    await page
      .getByRole("button", { name: "Generar borrador", exact: true })
      .click();
    await page
      .getByRole("button", { name: "Revisar en checkout", exact: true })
      .click();
    await page
      .getByRole("button", { name: "Crear pedido", exact: true })
      .click();
    await row(7).waitFor();
    await nav("Productos");
    assert.match(
      await page.getByRole("row", { name: /Remera negra L/ }).innerText(),
      /13/,
    );
    await nav("Pedidos");
    await row(7)
      .getByRole("button", { name: "Ver detalle", exact: true })
      .click();
    await page
      .getByRole("button", { name: "Pagar con Mercado Pago", exact: true })
      .click();
    await page.getByText(/Checkout de prueba preparado/).waitFor();
    await page
      .getByRole("button", {
        name: "Simular acreditación webhook",
        exact: true,
      })
      .click();
    await page.getByText("Aprobado", { exact: true }).waitFor();
    assert.match(
      await page.locator(".payment-panel").innerText(),
      /Modo simulado: no acredita dinero real/,
    );
    await page.evaluate(() => {
      if (document.activeElement instanceof HTMLElement)
        document.activeElement.blur();
    });
    await page.screenshot({
      path: path.join(
        process.env.UI_CAPTURE === "1"
          ? path.join(__dirname, "../docs/screenshots")
          : output,
        "10-approved-payment-and-receipt.png",
      ),
    });
    const download = page.waitForEvent("download");
    await page
      .getByRole("button", { name: "Descargar comprobante (PDF)", exact: true })
      .click();
    const pdf = await download;
    assert.equal(await pdf.failure(), null);
    await pdf.saveAs(path.join(output, "paid-receipt.pdf"));
    const bytes = fs.readFileSync(path.join(output, "paid-receipt.pdf"));
    assert.equal(bytes.subarray(0, 8).toString(), "%PDF-1.4");
    assert.match(bytes.toString(), /DEMO-7/);
    assert.match(bytes.toString(), /NO FISCAL/);
    await close();
    await nav("Productos");
    assert.match(
      await page.getByRole("row", { name: /Remera negra L/ }).innerText(),
      /13/,
    );
    await nav("Reportes");
    assert.match(
      await page.locator(".report-kpi").first().innerText(),
      /184\.000/,
    );
    await page.reload({ waitUntil: "networkidle" });
    await page
      .getByRole("heading", { name: "Reportes", exact: true })
      .waitFor();
    assert.match(
      await page.locator(".report-kpi").first().innerText(),
      /147\.000/,
    );
    await page
      .getByRole("button", { name: "Restablecer demo", exact: true })
      .click();
    await page
      .getByRole("dialog", { name: "Restablecer demostración", exact: true })
      .waitFor();
    await page
      .getByRole("button", { name: "Restablecer", exact: true })
      .click();
    await page.getByLabel("Modo demostración", { exact: true }).waitFor();
    assert.match(
      await page.locator(".report-kpi").first().innerText(),
      /147\.000/,
    );
    assert.equal(apiRequests.length, 0);
    assert.deepEqual(errors, []);
    console.log(
      "PASS showcase: no API calls; dynamic stock, draft review/checkout, four real exports, simulated approval/PDF, KPIs, hash reload and reset.",
    );
  } finally {
    await browser.close();
  }
})().catch((e) => {
  console.error(e);
  process.exitCode = 1;
});
