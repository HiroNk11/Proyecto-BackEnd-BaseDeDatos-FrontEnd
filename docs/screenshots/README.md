# Screenshot provenance

The current images document the operational UI and explicit browser-local showcase. They replace the earlier SQL-backed captures; these are not evidence of a hosted backend or external payment verification.

| File | Scenario |
| --- | --- |
| `01-catalog-and-order-flow.png` | Catalog-backed draft and compact checkout summary |
| `02-orders-management-filters.png` | Orders in all six states and operational filters |
| `03-order-status-timeline.png` | Browser-local audited state timeline |
| `04-inventory-stock-movements.png` | Stock adjustment draft and local movement history |
| `05-catalog-stock-availability.png` | Available, low-stock and exhausted products |
| `05-ai-order-drafting.png` | Read-only local draft with insufficient-stock warning |
| `06-operational-reports.png` | Dynamic KPIs, CSV/XLSX exports and comparison panels |
| `07-payments-and-receipts.png` | Checkout simulation actions and client PDF download |
| `08-dark-operational-reports.png` | Operational reports in dark mode |
| `09-dark-ai-copilot.png` | Reviewed local draft in dark mode |
| `10-approved-payment-and-receipt.png` | Approved simulated payment, confirmed order and client PDF action |

- Captured December 1, 2026 with Playwright/Google Chrome: **1440 x 1080**, device scale factor **1**, without resizing or compositing.
- Same React screens as the real client, in explicit `showcase` mode. The local Axios adapter makes no API requests; no intercepted HTTP responses or credentials are used.
- Seven fictional products, four customers and six seeded orders; the approval image includes a newly drafted/paid order. Sample emails use `example.invalid`.
- Drafting is read-only. Checkout reserves stock; cancellation releases once. Movements/history and KPIs are local to the current browser session.
- CSV/XLSX and client PDFs are actual downloadable files. No real payment, server HMAC, JWT/OIDC or SQL transaction is executed by the static demo.
- [Commands and limits](../SHOWCASE.md). The real API capture helper `tests/ui-polish.cjs` remains available separately.
