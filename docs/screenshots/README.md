# Official screenshots / Capturas oficiales

Regenerated on 2026-12-02 at **1440×1080**, device scale factor **1**. These images show the explicit browser-only showcase with fictional, in-memory session data, using the same React UI as the API client. They are not captures of production customers or proof of a deployed backend.

Regeneradas el 2026-12-02 a **1440×1080**, escala **1**, desde el showcase del navegador con datos ficticios en memoria. No contienen tokens ni clientes reales; no prueban la ejecución de un backend desplegado.

| File | View |
| --- | --- |
| `01-catalog-and-order-flow.png` | catalog and order flow |
| `02-orders-management-filters.png` | orders management filters |
| `03-order-status-timeline.png` | order status timeline |
| `04-inventory-stock-movements.png` | inventory stock movements |
| `05-ai-order-drafting.png` | ai order drafting |
| `05-catalog-stock-availability.png` | catalog stock availability |
| `06-operational-reports.png` | operational reports |
| `07-payments-and-receipts.png` | payments and receipts |
| `08-dark-operational-reports.png` | dark operational reports |
| `09-dark-ai-copilot.png` | dark ai copilot |
| `10-approved-payment-and-receipt.png` | approved simulation and PDF receipt |

Reproduce from the repository root after building and serving the showcase on 4188:

```powershell
$env:UI_CAPTURE='1'
node tests/showcase-flow.cjs
node tests/showcase-browser.cjs
```

The script audits light/dark and responsive views with axe and asserts zero API requests or console errors. See `docs/SHOWCASE.md`.
