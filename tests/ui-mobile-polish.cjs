const {
  chromium,
} = require("../ComercioPedidos/frontend/node_modules/playwright");
const AxeBuilder =
  require("../ComercioPedidos/frontend/node_modules/@axe-core/playwright").default;
const fs = require("fs");
const assert = require("node:assert/strict");
const path = require("node:path");
const output = path.join(__dirname, "../.ux-artifacts/ui-polish");
fs.mkdirSync(output, { recursive: true });
assert(process.env.COMERCIO_UI_TOKEN, "Provide an ephemeral local Admin token");
(async () => {
  const browser = await chromium.launch({ channel: "chrome" });
  try {
    const context = await browser.newContext({
      viewport: { width: 390, height: 844 },
    });
    const page = await context.newPage();
    await page.goto("http://localhost:8087");
    await page
      .getByRole("button", { name: "Acceso de desarrollo", exact: true })
      .click();
    await page
      .getByLabel("Access token", { exact: true })
      .fill(process.env.COMERCIO_UI_TOKEN);
    await page.getByRole("button", { name: "Usar token", exact: true }).click();
    await page.getByText("Remera negra L", { exact: true }).first().waitFor();
    await page.screenshot({ path: output + "/mobile.png" });
    const result = await new AxeBuilder({ page })
      .withTags(["wcag2a", "wcag2aa", "wcag21aa"])
      .analyze();
    fs.writeFileSync(
      output + "/mobile-accessibility.json",
      JSON.stringify(
        result.violations.map((v) => ({
          id: v.id,
          nodes: v.nodes.map((n) => ({
            target: n.target,
            summary: n.failureSummary,
          })),
        })),
        null,
        2,
      ),
    );
    console.log(JSON.stringify({ violations: result.violations.length }));
    assert.equal(result.violations.length, 0);
  } finally {
    await browser.close();
  }
})().catch((e) => {
  console.error(e.message);
  process.exitCode = 1;
});
