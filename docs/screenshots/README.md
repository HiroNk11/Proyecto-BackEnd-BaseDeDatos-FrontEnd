# Screenshot provenance

These images document the UI refresh on top of Stages 1�6, captured against the repository API and an isolated SQL Server LocalDB database.

| File | Scenario |
| --- | --- |
| `01-catalog-and-order-flow.png` | Draft order with two catalog items, current availability, quantities and estimated total |
| `02-orders-management-filters.png` | Orders across all six states with date/customer/state filters |
| `03-order-status-timeline.png` | Order detail with Pending → Confirmed → In preparation audit entries |
| `04-inventory-stock-movements.png` | Product below its minimum threshold, a restocking draft and preceding audited adjustments |
| `05-catalog-stock-availability.png` | Apparel catalog with available, low-stock and out-of-stock items |
| `05-ai-order-drafting.png` | Real fallback parser with resolved items and an insufficient-stock warning |
| `06-operational-reports.png` | Nonzero KPIs, CSV/XLSX exports and comparative product/state panels |
| `07-payments-and-receipts.png` | Simulated payment preference, payment status and authenticated PDF download action |
| `08-dark-operational-reports.png` | Reports in the optional persisted dark theme |
| `09-dark-ai-copilot.png` | Reviewable draft and stock warnings in the dark theme |

- Capture date: December 1, 2026.
- Headless Google Chrome driven by Playwright; viewport **1440 × 1080**, device scale factor **1**, PNG viewport captures without resizing or compositing.
- Spanish application UI, `es-AR` locale, UTC browser timezone, light theme, plus two optional dark-theme examples.
- Real ASP.NET Core API and SQL Server LocalDB with all six migrations applied; no intercepted/mocked HTTP responses or hidden error banners.
- Authentication: an expiring local `dotnet user-jwts` Admin token, entered through the development control. No token, signing key or account credential is included in these files.
- Isolated fictional dataset: seven apparel products, four customers, six orders, stock reservations/releases, receipts and manual adjustments. Size/color values are product labels, not independently modeled variants. `example.invalid` customer emails are synthetic.
- The order composer and replenishment form are unsubmitted drafts. Audit entries were created through authenticated API operations.
- The temporary application processes were stopped after capture. The temporary database and token output were removed.

The previous hosted-demo images (`dashboard.png`, `flujo-principal.png`, `movimientos-stock.png`) were replaced and removed after checking repository references. The public hosted demo remains a separate showcase and may differ from this local implementation.
