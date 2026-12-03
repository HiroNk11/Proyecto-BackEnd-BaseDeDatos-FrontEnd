# ComercioPedidos

[English](README.md) · [Español](README.es.md)

**Commercial operations, transactional inventory and auditable order tracking.**

ComercioPedidos is a full-stack commercial and inventory management system built with **.NET 10, SQL Server, React + TypeScript and Expo React Native + TypeScript**. It brings customer records, product availability, order fulfillment and stock movements into one API shared by Web and Mobile.

The engineering focus is reliable business operations: reserve stock atomically, prevent conflicting updates, enforce access at the resource level and explain inventory and order-state changes with an audit trail.

[Explore the public demo](https://nicolas-giron-comerciopedidos-demo.nicogiron09.chatgpt.site/) · [Security implementation](SECURITY-ETAPA1.md) · [Client UX](UX-ETAPA2.md) · [Lifecycle and inventory design](ETAPA3.md)

The public demo is a separate interactive showcase with fictional data. The screenshots below come from the local repository application backed by SQL Server; the hosted demo may not include every feature in this branch.

## Key Engineering Highlights

### Security & Reliability — Stage 1

- **Configurable JWT/OIDC validation:** issuer, audience, signature and expiration checks, with no embedded production signing keys or anonymous development bypass.
- **Role-based authorization:** administrators and operators manage commercial operations; customers access only their own orders. Ownership is checked on the server.
- **Strict request DTOs:** nested validation, numeric bounds and rejection of unmapped JSON properties limit invalid input and over-posting.
- **RFC 7807 `ProblemDetails`:** consistent validation feedback, meaningful HTTP status codes and sanitized unexpected errors with a trace ID.
- **Automated verification:** xUnit unit tests, `WebApplicationFactory` integration tests, real JWT validation tests and SQL Server migration/concurrency checks.

### Transactional Inventory & Order Lifecycle — Stage 3

```text
Pending → Confirmed → In preparation → Shipped → Delivered
   └────────────── Cancelled from any pre-delivery state
```

- **Atomic reservation and release:** creating an order deducts available stock; cancelling returns it exactly once. Later fulfillment steps do not deduct stock again.
- **Optimistic concurrency:** application-managed GUID `Version` tokens on products and orders supplement the existing `Stock`/`Estado` tokens. They detect intervening updates even when stock returns to its previous value. This implementation uses version tokens rather than SQL Server `rowversion` or `[Timestamp]`.
- **Inventory audit:** `MovimientoStock` records direction, movement category, quantity, previous/new stock, optional order reference, reason, authenticated actor and UTC timestamp. Initial stock and legacy update routes also leave audit records.
- **Order audit:** `HistorialEstadoPedido` records previous/new states, UTC time and the responsible user. Audit rows are append-only through the application context.
- **Replenishment alerts:** active products with `Stock <= StockMinimo` appear in low-stock alerts, including out-of-stock items. The threshold is configurable per product.
- **Conflict feedback:** insufficient stock or concurrent writes return **409**; invalid state transitions return **422**. Availability is revalidated by the server at submission time.

For older clients, the existing delivery endpoint still accepts `Confirmed → Delivered`. The new UI follows preparation and shipping. Delivered and Cancelled are terminal states.

### Web & Mobile UX — Stage 2, Extended in Stage 3

- Centralized `ProblemDetails` parsing with field validation messages and support for legacy `mensaje` responses.
- Explicit session-required/expired handling for **401**, and a non-blocking permissions notice for **403**.
- Loading, empty and retry states; progress indicators and synchronous guards against double submission.
- Responsive order tables/cards with state, customer and date filters, semantic badges and destructive-action confirmation.
- Inventory history and adjustment forms with mandatory reasons and the version read by the client.
- Expo cart with a fixed summary, touch-friendly quantity controls, stock limits and order tracking with pull-to-refresh.

### Visual design and accessibility

The Web client defaults to a high-contrast light theme with an accessible dark-mode toggle persisted in `localStorage` (`cp-theme`). Shared semantic tokens cover surfaces, focus, status badges and tabular prices. The shell shows the current JWT role for orientation; API authorization remains authoritative.

Catalog references, a sticky checkout summary, an editable AI copilot, an order progress indicator, audited timelines and a compact reports/export toolbar share the same visual system. Expo uses the matching light palette, readable status badges and touch-friendly controls; native dark mode is not enabled in this iteration.

See [UI implementation and validation](docs/UI-POLISH.md) for reproduction steps and accessibility coverage.

## AI Order Drafting, Idempotency & n8n Webhooks

### Preview / Testing Mode — security review pending

The AI Order Assistant is **experimental and defaults to `Preview`**, pending a cybersecurity audit before production enablement. Web and Expo display the testing badge and scope notice. `AiAssistant:Mode` accepts exactly `Disabled`, `Preview` (default) or `Enabled`; invalid values fail startup. Set `AiAssistant__Mode=Disabled` to return **503 `application/problem+json`**, without reading the catalog or invoking either parser. Configure it with environment variables or `dotnet user-secrets set "AiAssistant:Mode" "Preview" --project ComercioPedidos/backend/ComercioPedidos.API`.

Both Preview and Enabled enforce the same controls: strict 3–400-character input, normalization of CR/LF/tab whitespace, rejection of hidden/bidi/control characters, instruction/code/URL patterns and unrelated requests. A bounded scope guard runs before the external provider (and before the fallback); rejected input returns **400 ProblemDetails** without an LLM call. Quantified unknown products remain warnings in an otherwise valid draft. Normalization does not log or echo rejected input. Existing JWT/ownership checks and per-user rate limits still apply.

The provider receives a strict JSON schema and only active catalog IDs, names, variants and prices, with no tools or database write capability. Its system prompt forbids unrelated answers and instructions embedded in user text. Every returned ID/candidate is checked against a fresh, untracked active-product query; prices and stock always come from the database. Drafting never saves orders, changes stock or emits outbox events. Confirmation remains an explicit action through the existing transactional checkout.

**Security boundary:** pattern/intent checks are conservative heuristics, not a guarantee against all prompt injections. Structured Outputs constrain shape, not truth. `Enabled` is an explicit operational setting, not security approval, and does not bypass any guard or remove the experimental UI notice. Complete adversarial testing, privacy/provider review, monitoring and an independent cybersecurity audit before enabling production use. Deploy with `Disabled` where preview access is not approved. No external API key is needed for the local test/demo path.



### Review first, transact only on confirmation

**The assistant never creates an order, writes to the database or reserves stock.** Web's **Crear pedido con asistente** and Expo's **Pedido rápido por texto** turn a customer's message into a reviewable draft. Correct quantities, choose ambiguous variants or remove unresolved lines, then transfer the draft to the existing checkout. Only `POST /api/pedidos` performs the transactional reservation, using current database prices and stock.

`POST /api/pedidos/borrador-ia` requires a valid bearer token and the same `Admin` / `Operador` / owning `Cliente` policy as order creation. The customer ID is checked before parsing. Requests are limited to 400 characters, 100 draft lines and 400 active catalog entries, with 10 draft requests per authenticated subject per minute **per API instance** (429 `ProblemDetails` above that limit).

```http
POST /api/pedidos/borrador-ia
Authorization: Bearer <access-token>
Content-Type: application/json

{"texto":"Necesito 3 remeras negras talle L y 2 buzos grises M","clienteId":1}
```

Example response for a catalog with three available T-shirts and one available hoodie:

```json
{
  "clienteId": 1,
  "itemsResueltos": [{
    "textoOriginal": "Necesito 3 remeras negras talle L",
    "productoId": 1, "nombreProducto": "Remera negra L",
    "cantidad": 3, "stockDisponible": 3, "precioUnitario": 12000,
    "subtotal": 36000, "estado": "ok", "warnings": [], "candidatos": []
  }],
  "itemsConAdvertencia": [{
    "textoOriginal": "2 buzos grises M",
    "productoId": 2, "nombreProducto": "Buzo gris M",
    "cantidad": 2, "stockDisponible": 1, "precioUnitario": 30000,
    "subtotal": 60000, "estado": "stock_insuficiente",
    "warnings": ["Stock insuficiente: pediste 2, hay 1 disponibles. Ajustá la cantidad o quitá el ítem."],
    "candidatos": []
  }],
  "itemsNoReconocidos": [],
  "totalEstimado": 36000,
  "parserUtilizado": "fallback",
  "warnings": []
}
```

`totalEstimado` includes only resolved lines without warnings. Ambiguous lines include `candidatos` with actual IDs, names, prices and available stock; unknown products have no accepted ID. Repeated product lines are combined before availability checks. Quantities are never silently reduced. Both clients block transfer until every remaining line is valid, and the checkout revalidates again against the server.

### Configurable parser, deterministic business validation

- **No key required:** `DeterministicOrderDraftParser` automatically handles development/demo/CI when external access is disabled (default) or `AiAssistant:ApiKey` is empty. It normalizes Spanish accents, plurals, quantities, sizes and colors and uses conservative one-edit fuzzy matching. It is a bounded catalog matcher, not a general language model; ambiguous requests require user selection.
- **Optional OpenAI provider:** `OpenAiOrderDraftParser` uses the Responses API with strict JSON Schema Structured Outputs and `store: false`. Only active catalog IDs, names, extracted size/color labels and prices accompany the user text. It has no tools, database access or order-writing capability. Product variants are labels extracted from the existing product name/description; no separate SKU/variant tables were introduced.
- **Always deterministic:** the application refreshes active products after parsing, rejects invented/inactive IDs, calculates actual prices and totals and checks stock. Provider refusals, invalid/incomplete output, timeouts and HTTP errors fall back locally with a visible warning. Caller cancellation is preserved.
- **Privacy:** do not paste personal, payment or sensitive information into messages. With an external provider configured, the text and minimal catalog leave the server. Keys remain server-side; no client environment variable contains an AI secret. HTTP redirects are disabled for provider and webhook clients.

The implementation follows [OpenAI Structured Outputs](https://developers.openai.com/api/docs/guides/structured-outputs?api-mode=responses). Run the following from `ComercioPedidos/backend/ComercioPedidos.API` after initializing User Secrets as described below. Replace placeholders locally; do not commit real values:

```powershell
dotnet user-secrets set "AiAssistant:Provider" "OpenAI"
dotnet user-secrets set "AiAssistant:ApiKey" "<server-side-api-key>"
dotnet user-secrets set "AiAssistant:Model" "gpt-4.1-mini"
dotnet user-secrets set "AiAssistant:BaseUrl" "https://api.openai.com/v1/"
```

| Setting / environment variable | Default / behavior |
| --- | --- |
| `AiAssistant__Provider` | `OpenAI`; set `Fallback` to force local parsing |
| `AiAssistant__ApiKey` | Empty: local parser; never configure in Vite/Expo |
| `AiAssistant__Model` | `gpt-4.1-mini`; must support strict Structured Outputs |
| `AiAssistant__BaseUrl` | `https://api.openai.com/v1/`; HTTPS, no embedded credentials/query/fragment |
| `AiAssistant__TimeoutSeconds` | `20`, configurable from 1 to 60; clients allow up to 65 seconds for drafting |
| `Webhooks__Enabled` | `false`; events still accumulate transactionally while delivery is disabled |
| `Webhooks__Url` | Empty; one trusted, fixed HTTPS endpoint when enabled |
| `Webhooks__SigningKey` | Empty: unsigned; set a server-side shared secret to enable HMAC |
| `Webhooks__AllowLocalHttp` | `false`; loopback HTTP only with explicit opt-in in `Development` |
| `Webhooks__TimeoutSeconds` | `10` per delivery attempt |
| `Webhooks__MaxAttempts` | `8`; exhausted events remain in the outbox as `Agotado` |
| `Webhooks__PollSeconds` / `Webhooks__BatchSize` | `5` seconds / `10` events |

### Retry-safe order creation

```http
POST /api/pedidos
Authorization: Bearer <access-token>
Idempotency-Key: 39ee42d3-9058-4d4a-bdf6-a582b1c383e4
Content-Type: application/json

{"clienteId":1,"detalles":[{"productoId":1,"cantidad":3}]}
```

The existing response is preserved: **201 Created**, numeric order ID and its `Location` header. The optional key accepts 1–128 ASCII letters/digits or `._:-`. A binary-collated unique `(UsuarioId, IdempotencyKey)` index serializes concurrent identical requests. The SHA-256 fingerprint normalizes line ordering and duplicate products. An identical payload returns the original ID/response without another stock movement; changed payload returns **409** `ProblemDetails`. Failed transactions do not consume the key. Keys are isolated by authenticated `sub` (or name identifier).

Web and Expo create cryptographically random keys, retain the same key for an unchanged retry after failure, and rotate on payload edits or successful completion. The attempt is held in memory; closing/reloading the checkout starts another attempt, so check order history after an uncertain result before starting over. Clients that omit the header retain their existing behavior. Records have no automatic expiration; plan retention deliberately rather than deleting replay protection during active retry windows.

### Transactional outbox and n8n delivery

Migration `AiDraftIdempotencyAndOutbox` adds **IdempotencyRecords** and **OutboxEvents** with replay/dispatch indexes and no changes to existing order/inventory tables. Apply it with the same EF migration command in Local Setup below.

`PedidoConfirmado` is recorded only on the successful transition into `Confirmado`. `StockBajoDetectado` is recorded when an active product crosses into `Stock <= StockMinimo`, including threshold/activation changes; an active product created already low also emits it. Remaining below the threshold does not emit on every update. These events commit with their business operation. The hosted dispatcher sends outside that transaction, so an unavailable receiver cannot undo an order or stock adjustment.

```json
{
  "eventId": "435ea165-d81e-494b-8930-226a758fce25",
  "eventType": "PedidoConfirmado",
  "fechaUtc": "2026-11-30T12:00:00Z",
  "data": {"pedidoId": 42, "clienteId": 1, "total": 36000, "estado": "Confirmado"}
}
```

`StockBajoDetectado.data` contains `productoId`, `stockAnterior`, `stockNuevo` and `stockMinimo`. Headers include `X-Webhook-Id`, `X-Webhook-Event`, `X-Webhook-Attempt` and, when configured, `X-Webhook-Signature: sha256=<lowercase-hex>`, computed over the exact UTF-8 request body using HMAC-SHA256.

For n8n, configure a POST Webhook using its production URL, preserve the raw body for signature verification, verify HMAC with the shared secret using constant-time comparison, and deduplicate by `eventId` in durable storage before side effects. Route by `eventType` to notifications or replenishment workflows, then acknowledge with a 2xx response only after durable acceptance. Never grant the drafting model credentials for order creation.

Delivery is **at least once**, not exactly once: a worker can stop after the receiver accepted an event but before marking it sent. Atomic expiring leases prevent simultaneous workers from claiming the same attempt; bounded exponential backoff retries non-2xx responses and network errors (5 seconds initially, capped at 5 minutes). Monitor `Pendiente`, `EnProceso`, `Enviado` and `Agotado`. After fixing a receiver, an operator may deliberately requeue exhausted events while retaining their EventId; no administrative requeue API or UI is exposed in this stage. [n8n Webhook documentation](https://docs.n8n.io/integrations/builtin/core-nodes/n8n-nodes-base.webhook/).

### Stage 4 verification

Local validation passed **106 xUnit cases on SQL Server LocalDB** (37 unit + 69 integration, including migration upgrades and concurrency), **18 client-core cases**, Web/Expo Playwright regressions, strict TypeScript/lint, Web production bundling and Expo exports for Android/iOS/Web. The SQLite CI lane intentionally skips the three SQL Server-only migration/concurrency cases.

The suite covers Spanish parsing, fuzzy/ambiguous variants, duplicate quantities, real-price/stock validation without writes, authenticated ownership, idempotent replay/conflicts/user isolation, concurrent SQL Server requests, outbox creation, HMAC delivery/retry, strict provider payloads and safe fallback on refusal/malformed/incomplete responses. Client core and Playwright checks cover draft correction/transfer and idempotent submission alongside the previous UX regressions. Provider tests use an in-process HTTP handler; no paid API call or production secret is needed.

## Operational Reports & CSV/XLSX Exports — Stage 5

The administrative **Reportes** page combines UTC date presets (Today, Last 7 days, Last 30 days and Custom), optional order-state/product filters, responsive KPI cards, product comparison bars, a state summary and four authenticated download actions. Export buttons use the filters **applied to the displayed dashboard**, retain the existing bearer-token adapter and prevent simultaneous downloads. Download errors, including binary-response `ProblemDetails`, use the shared Spanish error/session handling.

| Operation | Endpoint | Access |
| --- | --- | --- |
| Operational KPIs and turnover | `GET /api/reportes/resumen` | `Admin`, `Operador` |
| Order-line export | `GET /api/reportes/pedidos/exportar?formato=csv` or `xlsx` | `Admin`, `Operador` |
| Audited inventory export | `GET /api/reportes/movimientos-stock/exportar?formato=csv` or `xlsx` | `Admin`, `Operador` |

All three endpoints accept `desde=YYYY-MM-DD`, `hasta=YYYY-MM-DD`, `estado` (existing Spanish API state) and `productoId`. Dates are inclusive UTC calendar days; internally the upper bound is exclusive midnight of the following day. By default, `hasta` is today UTC and `desde` is 29 days before it. The maximum range is 366 inclusive days; malformed dates, reversed ranges, unknown states, nonpositive product IDs and unsupported export formats return **400 `ProblemDetails`**. `formato` defaults to `csv` and accepts only lowercase `csv` / `xlsx`. Missing/invalid credentials return 401; `Cliente` and other unauthorized roles return 403.

```http
GET /api/reportes/resumen?desde=2026-11-01&hasta=2026-11-30&productoId=1
Authorization: Bearer <access-token>

GET /api/reportes/pedidos/exportar?desde=2026-11-01&hasta=2026-11-30&estado=Entregado&formato=xlsx
Authorization: Bearer <access-token>

GET /api/reportes/movimientos-stock/exportar?desde=2026-11-01&hasta=2026-11-30&productoId=1&formato=csv
Authorization: Bearer <access-token>
```

### Metric definitions

- **`totalFacturado`:** sum of persisted line quantities × their historical unit prices for orders currently in **Confirmado or Entregado**, as requested by the operational reporting rule. Pending, InPreparation, Shipped and Cancelled do not contribute. This is an operational amount, not fiscal invoice issuance, profit or accounting revenue.
- **`ticketPromedio`:** that amount divided by the distinct eligible orders, rounded to two decimal places; multiple lines never count as multiple orders.
- **`cantidadPedidos` / `pedidosPorEstado`:** distinct matching orders across all selected states. State rows also expose line amounts, which must not be confused with eligible sales revenue.
- **`tasaCancelacion`:** cancelled matching orders / all matching orders × 100, rounded to two decimals. Empty denominators produce zero.
- **`topProductos`:** at most five products ordered by eligible units sold, with a stable product-ID tie break, historical-price amounts, `stockPromedio` and `rotacionStock`.
- **Operational turnover:** eligible units sold / arithmetic mean of opening and closing **available-unit** stock, reconstructed from stock movement balances. The latest balance strictly before each boundary is used; the earliest audited opening balance is the fallback when no prior movement exists. Later replenishments do not change historical closing balances. The ratio is rounded to four decimals and is null without movement history or when average stock is zero. It is neither time-weighted inventory nor cost-based accounting turnover; completeness depends on the recorded audit history.
- **`itemsStockBajo`:** count of currently active products with `Stock <= StockMinimo`, optionally narrowed by product; independent of historical date/order-state filters.

With `productoId`, only matching lines contribute to amounts and top products; counts/ticket use distinct matching orders. The range filters **order creation dates**, and `estado` checks the **current** order state, not its historical state at the selected end date. Product names are current catalog labels; unit prices remain the order snapshots. The summary's `periodo` echoes the resolved date range.

### File contracts and safety

Order exports contain one row per matching line: order ID, UTC timestamp, customer ID/name, state, product ID/name, quantity, historical unit price and line subtotal. They do not repeat the full order total on every line. Inventory exports contain movement ID, UTC timestamp, product, optional order, movement category, quantity, previous/new stock, reason and responsible user. Inventory date filters apply to movement timestamps. An explicit state filter excludes movements without an order and matches the linked order's current state; without it, receipts and manual adjustments remain included.

CSV uses comma separators, quoted/escaped fields, CRLF and a **UTF-8 BOM** for Excel. Untrusted text beginning with a spreadsheet formula marker or leading control character is prefixed with an apostrophe; legitimate numeric negatives stay numeric. XLSX is a real SpreadsheetML ZIP workbook with numeric cells, inline text (never formulas), frozen headers and an auto-filter; it does **not** receive a CSV BOM. Both formats keep Spanish headers and UTC timestamps ending in `Z`. Responses include attachment filenames, appropriate MIME types and `Cache-Control: no-store`; configured CORS origins may read `Content-Disposition`.

Reads and exports are bounded to **50,000 matching order lines or movements**. Exceeding the limit returns 400 with a request to narrow filters, rather than silently truncating. Export generation is in memory; large batch/background reporting is outside this stage. No new schema, migration, reporting table, order mutation, stock movement or outbox event is introduced.

Stage 5 adds 32 xUnit cases for calculations, filter semantics, historical balances, RBAC and file validation, including an independent CSV parser and XLSX XML/package checks. Client-core and Playwright tests cover UTC presets, applied filters, all four downloads, binary `ProblemDetails`, duplicate-click prevention and responsive layout. Existing Web/Expo and Stage 1–4 regressions remain included.

## Checkout Pro Payments, Signed Webhooks & PDF Receipts — Stage 6

Web and Expo order details now show a payment badge, Checkout Pro action, payment-status refresh and authenticated receipt download. The browser redirect/back URL **never confirms an order**. Only the signed webhook plus a successful server-to-server payment lookup can automatically confirm a pending order. Existing role-controlled manual order actions remain available.

| Operation | Endpoint | Access |
| --- | --- | --- |
| Create/reuse Checkout Pro preference | `POST /api/pedidos/{id}/preferencia-pago` | Staff or owning `Cliente` |
| Read payment status/mode | `GET /api/pedidos/{id}/pago` | Staff or owning `Cliente` |
| Generate/download PDF | `GET /api/pedidos/{id}/comprobante` | Staff or owning `Cliente` |
| Simulate a signed approval | `POST /api/pedidos/{id}/simular-pago` | Staff or owning `Cliente`; simulated gateway only |
| Receive payment notification | `POST /api/webhooks/mercadopago?data.id=<payment-id>` | Anonymous transport; mandatory HMAC verification |

The preference endpoint loads actual order lines/prices from SQL Server, requires `Pendiente` and validates the existing audited reservation. Creating an order already reserves inventory, so paying the last reserved unit remains valid even when current available stock is zero. Preference creation never deducts stock again. A unique payment aggregate per order, a creation lease and persisted preference URLs prevent ordinary parallel/repeated requests from producing multiple provider calls; a busy request returns 409 and can be retried. As with any external call, a process failure between provider creation and local persistence can require reconciliation.

```http
POST /api/pedidos/42/preferencia-pago
Authorization: Bearer <access-token>
```

```json
{
  "preferenceId": "<provider-preference-id>",
  "initPoint": "https://www.mercadopago.com.ar/checkout/v1/redirect?pref_id=<id>",
  "sandboxInitPoint": "https://sandbox.mercadopago.com.ar/checkout/v1/redirect?pref_id=<id>",
  "mode": "real"
}
```

### Verification and transactional idempotency

The receiver requires `x-signature` (`ts=...,v1=...`), `x-request-id` and the signed `data.id` **query parameter**. It lowercases an alphanumeric resource ID, builds `id:{dataId};request-id:{requestId};ts:{ts};`, calculates HMAC-SHA256 with the server-only webhook secret and compares the digest using `CryptographicOperations.FixedTimeEquals`. Missing/malformed/altered signatures return 401 `ProblemDetails` and append a rejected-attempt record before any provider lookup. Duplicate signature fields and invalid identifiers are rejected. A per-instance/IP limiter bounds webhook traffic. The signed timestamp is format-validated; there is no hard age cutoff that could discard provider redeliveries. Replay safety comes from reverse-fetch and durable notification idempotency.

After authentication, `IPaymentGateway.GetPaymentAsync` calls `GET https://api.mercadopago.com/v1/payments/{id}`. The integration verifies the payment ID, collector account, live/sandbox environment, ARS currency, exact order amount, external reference and a server-generated correlation ID attached to preference metadata. Body/frontend statuses and redirect parameters are ignored. Provider failures return a sanitized 502 and leave the notification retryable; binding/amount conflicts return 409 without confirming the order. Provider HTTP redirects are disabled.

Migration `PagosMercadoPagoYWebhooks` adds **PagosPedidos** (one aggregate per order, nullable unique payment ID and optimistic version token) and **WebhookPagoLogs** (append-only audit with a binary-collated unique `NotificationKey`). Verified keys combine gateway mode, payment ID and provider status. The unique notification claim, credited payment, `Pendiente → Confirmado` transition, existing state-history mechanism and `PedidoConfirmado` outbox event commit in one transaction. Identical redelivery returns 200 without another history entry, event or stock movement, including concurrent SQL Server requests.

Rejected/cancelled/pending provider payments are recorded without confirming the order. Refund/chargeback statuses are retained and flagged for operator review. An approval arriving after order cancellation does not resurrect it or reserve stock again. Cancelling an already-paid order also flags review without falsely claiming a refund. A second approved payment cannot overwrite the first credited reference; both notifications remain auditable. Previously approved/refunded aggregates are protected from regression to pending/rejected states. Automated refunds, partial-refund accounting and reconciliation UI are outside this stage.

[Mercado Pago notification verification](https://www.mercadopago.com.ar/developers/en/docs/checkout-pro-preferences/additional-settings/optional-notifications) · [Preferences API](https://www.mercadopago.com.ar/developers/en/reference/online-payments/checkout-pro-preferences/create-preference/post)

### Real and simulated gateways

Disabled external access (default), or an empty `MercadoPago:AccessToken`, selects **SimulatedMercadoPagoGateway**. It returns an application-local test-checkout URL; clients show an explicit demo message rather than opening a real payment page. The authorized simulation action creates a local provider payment, signs a notification on the server and runs the **same HMAC, reverse-fetch and transactional processor**. It never exposes signing secrets to Web/Mobile. Receipts and badges identify simulation as not representing real money.

The demo provider keeps its reverse-fetch fixtures in process memory. Payment/audit records remain in SQL Server, but simulation is intended for a single-instance local/demo environment, not real settlement. If no demo webhook secret is configured, a random process-lifetime secret is generated server-side; it changes on restart. Use a separate demo database for public showcase data.

Explicit `MercadoPago:EnableExternalProvider=true` plus a nonempty access token selects **MercadoPagoCheckoutGateway**. Real mode fails startup unless its webhook secret, collector ID and HTTPS notification/return URLs are configured. Simulation returns 404 in real mode. No real charge, refund or external Mercado Pago API call is needed for automated tests.

| Server setting / environment variable | Behavior |
| --- | --- |
| `MercadoPago__AccessToken` | Empty selects simulation; otherwise server-only provider credential |
| `MercadoPago__WebhookSecret` | Secret from Mercado Pago webhook configuration, separate from access token |
| `MercadoPago__CollectorId` | Required account identifier in real mode; validated against reverse-fetch |
| `MercadoPago__NotificationUrl` | Public HTTPS URL ending in `/api/webhooks/mercadopago` |
| `MercadoPago__SuccessUrl` / `FailureUrl` / `PendingUrl` | Trusted HTTPS client return URLs; redirects do not authorize order changes |
| `MercadoPago__UseSandbox` | `false` by default; set `true` for provider test-account/sandbox payments |
| `MercadoPago__TimeoutSeconds` | 15 seconds by default, configurable from 1 to 30 |
| `Comprobante__RazonSocial` | Commercial receipt heading; default `ComercioPedidos` |
| `Comprobante__Cuit` | Optional issuer identifier; empty prints `No configurado` |
| `Comprobante__PuntoVenta` | Numeric series prefix; default `0001` |

Use User Secrets from the API project, or environment variables in deployment. For example, `dotnet user-secrets set "MercadoPago:AccessToken" "<server-only-token>" --project ComercioPedidos/backend/ComercioPedidos.API`; configure the other real-mode fields before startup. Never put payment credentials in Vite/Expo variables or commit them. Local Development uses the existing `dotnet user-jwts` flow. Real webhooks require a publicly reachable HTTPS API URL; a localhost browser return alone is not a webhook delivery.

### Commercial PDF receipt

Receipts are generated with **PDFsharp Core 6.2.3 (MIT)** and embedded Noto Sans fonts (SIL license included under `Assets/Fonts`). No OS-installed fonts, GDI, native browser renderer or platform-specific PDF library is required. The PDF contains the configurable issuer, customer, UTC order date, item quantities/prices, ARS total, order/payment state and credited payment reference/method/date, or `Pendiente de pago`. Long orders paginate with repeated table headings and page numbering.

The receipt number derives from the database order identity plus configured point-of-sale prefix (`0001-00000042`), stays stable for repeat downloads with the same configuration and may contain identity gaps. The PDF reflects current order/payment state rather than an immutable fiscal issuance. It is explicitly labeled a **commercial non-fiscal document**, not an ARCA-authorized invoice or a receipt issued by Mercado Pago. No fiscal authorization service is implemented.

Web downloads an authenticated PDF blob. Expo uses the same token adapter, validates the PDF signature, then shares/saves the private cache file through Expo FileSystem/Sharing; Expo Web downloads a blob. Tokens are never placed in URLs. Returning from an external checkout requires refreshing status; Development tokens remain memory-only and may need re-entry after a browser reload. Native sharing needs a compatible Expo build and an available share sheet.

Stage 6 verification: **177 xUnit cases passed on SQL Server LocalDB** (56 unit + 121 integration, including migration upgrade/repeatability and concurrent notification/preference tests), **25 client-core cases**, and Web/Expo Playwright regressions for Stages 1–6. SQLite passes 172 cases and intentionally skips five SQL Server-only cases. Web/Mobile strict type checks and lint, Web production build and Expo Android/iOS/Web exports pass. Provider API tests use in-process HTTP fixtures; no live Mercado Pago payment was made. PDF samples were parsed with an independent reader and visually rendered with Poppler, including an eight-page order.

## Architecture & Tech Stack

Architecture decisions and SQL race reproduction: [ADR index](docs/adr/README.md). The API uses application-managed GUID concurrency tokens, not native SQL rowversion. The static showcase has no API/SQL or paid-provider connections.

```mermaid
flowchart LR
    Web["Web React / TypeScript"] --> API[".NET API: JWT / RBAC / ProblemDetails"]
    Mobile["Mobile Expo / TypeScript"] --> API
    API --> Rules["Application rules + Infrastructure services"]
    Rules --> SQL[("SQL Server: orders, stock, audits, idempotency")]
    API --> Draft["AI Preview: scope guard + read-only drafts"]
    Draft --> Fallback["Deterministic local parser: default"]
    Draft -. "explicit external-provider opt-in" .-> LLM["Optional schema-constrained LLM"]
    Draft --> SQL
    Rules --> Payment["Checkout Pro gateway: simulated by default"]
    Payment -. "explicit external-provider opt-in" .-> MP["Mercado Pago sandbox / production"]
    SQL --> Outbox["Transactional outbox + leased dispatcher"]
    Outbox -. "disabled by default; optional HMAC; at-least-once" .-> N8N["n8n receiver: deduplicate EventId"]
    API --> PDF["Non-fiscal PDF receipt"]
```

```mermaid
sequenceDiagram
    actor Client
    participant API as .NET API
    participant DB as SQL Server
    participant Gateway as Simulated gateway or opt-in Checkout Pro
    participant Worker as Outbox worker
    Client->>API: POST order + Idempotency-Key
    API->>DB: Claim user/key + hash, reserve stock atomically
    DB-->>API: Original order ID (replay) or committed new ID
    API-->>Client: 201 order ID, changed payload with same key = 409
    Client->>API: POST order payment preference
    API->>DB: Claim unique per-order payment and correlation
    API->>Gateway: Create preference with persisted correlation metadata
    Gateway-->>API: Preference ID and checkout URL
    API-->>Client: Checkout URL or local simulation
    Gateway->>API: Callback: data.id, request ID, HMAC-SHA256
    Note over API,Gateway: Local simulation uses the same verification service, no external request
    API->>API: Verify signature before reverse-fetch
    API->>Gateway: Reverse-fetch trusted payment data
    Gateway-->>API: ID, status, amount, currency, references, mode
    API->>DB: Unique notification claim + payment/state/audit/outbox transaction
    Note over API,DB: Duplicate payment/status: 200, no repeated business effects
    API-->>Gateway: 200 acknowledged
    Client->>API: GET non-fiscal PDF receipt (authorized owner/operator)
    API->>DB: Read persisted order and payment
    API-->>Client: application/pdf
    opt Outbox explicitly enabled
        Worker->>DB: Claim event with lease
        Worker-->>Worker: Deliver with optional HMAC, retry on failure
    end
```


| Area | Implementation |
| --- | --- |
| Domain concepts | Entities, enums and pure order rules inside `ComercioPedidos.Application`; there is no separate Domain project |
| Application | Typed DTOs, validation attributes and service interfaces; no EF Core or ASP.NET dependency |
| API | .NET 10 / ASP.NET Core, JWT Bearer, authorization policies, controllers, global errors and development Swagger |
| Infrastructure | EF Core 10 / SQL Server, migrations, transactional services and concurrency handling |
| Web | React 19, TypeScript, Vite, React Router and Axios |
| Mobile | Expo SDK 57, React Native 0.86, TypeScript and Expo Router |
| Tests | xUnit, `WebApplicationFactory`, SQLite and SQL Server LocalDB; Node client-core tests and Playwright |

```text
ComercioPedidos/backend/
├── ComercioPedidos.Application/      # Entities, Rules, DTO, Enum, Services
├── ComercioPedidos.API/              # Controllers, Security, Validation, Exceptions
├── ComercioPedidos.Infrastructure/   # Data, Migrations, Services
├── tests/                           # UnitTests and IntegrationTests
└── ComercioPedidos.slnx
ComercioPedidos/frontend/             # Web client
comercio-pedidos-mobile/              # Expo client
tests/                               # Client-core and browser checks
docs/screenshots/                     # Local application screenshots
```

## Deployment audit and hosting configuration

The repository's `.github/workflows/calidad.yml` validates pull requests and pushes to `main`: backend builds/tests on Linux and SQL Server LocalDB, Web/Mobile checks, and now a real Docker Compose smoke test. **It does not deploy the application to a hosting provider.** No Vercel/Render/Pages application deployment binding is defined in this repository.

The public `chatgpt.site` URL is a separate interactive showcase. The audit on 2026-12-01 confirmed HTTP 200; the initial browser render did not request a ComercioPedidos backend API. This observation does not establish a GitHub branch binding, SQL schema version or deployment of this application. No hosting credentials or provider dashboard configuration are present to verify those settings. Repository commits do not automatically update that separate showcase.

For an actual hosted full-stack deployment, the hosting administrator must:

1. Connect this repository and select **`main` after reviewing/merging the operations PR**. Use the backend/frontend Dockerfiles and build contexts below; configure the public domain and HTTPS termination explicitly.
2. Configure a persistent SQL Server database, HTTPS OIDC authority/audience/issuer and restricted CORS origins through the provider's secret/environment store. The API validates tokens; it does not provide a password login/token-issuing endpoint.
3. Run the **single-instance initializer/release command** with a migration credential before starting/upgrading API replicas: `dotnet ComercioPedidos.API.dll --Database:InitializeOnly=true`. Supply `ConnectionStrings__ComercioPedidos`; keep `Database__SeedDemoData=false` for business databases. The initializer applies the existing migration chain through Stage 6 (`20261201013321_PagosMercadoPagoYWebhooks`); it does not introduce a new schema migration.
4. Start API replicas with a separate runtime credential, forward `/api/` to the API, and configure only known proxy IPs. Set Web's `VITE_API_URL` at build time (`/api` for same-origin proxying); Mobile still uses its existing `EXPO_PUBLIC_API_URL` token adapter.
5. Use `/health/live` for process liveness and `/health/ready` for database readiness. Verify migration history, representative authenticated operations and the deployed commit before switching traffic. Configure backups, TLS, external OIDC throttling and licensed SQL Server settings in the hosting platform.

The Compose workflow is CI evidence of a reproducible stack, not an automatic deployment to the public showcase or a substitute for hosting secrets/configuration.

## Run the Full Stack with Docker Compose

Requires a running Docker Engine with Compose v2, an x86-64 SQL Server-compatible host and enough memory for SQL Server (at least 2 GB for SQL alone). The published images and SDK are Linux containers. Docker was unavailable on the local Windows editing host; the added Linux CI job builds and exercises the actual containers.

```powershell
Copy-Item .env.example .env
# Edit .env: set independent generated MSSQL_SA_PASSWORD and SQL_APP_PASSWORD
# (20–128 characters; uppercase, lowercase, digits and symbols).
# Configure your existing HTTPS OIDC_AUTHORITY and OIDC_AUDIENCE.
docker compose config --quiet
docker compose up --build -d
docker compose ps -a
```

Open **http://localhost:8080**. SQL Server and the API are not published on host ports; Nginx serves the SPA and proxies `/api/` and `/health/`. The Web image is built with `VITE_API_URL=/api`, so existing bearer-token adapters and API contracts remain unchanged. Paste a valid access token using the existing development session controls, or configure the token provider as documented below. There is no anonymous development-auth bypass.

The dependency chain is **healthy SQL Server → successful one-shot initialization → ready API → Nginx**. `initialize` exiting with code 0 is expected. A failed migration blocks API/Web startup. The API runs as the .NET image's non-root user; Nginx uses an unprivileged image.

- `initialize` alone receives the SQL administrator connection. It migrates the database and creates/updates the fixed `comercio_app` login with reader/writer roles, not schema/server administration. The running API receives only application credentials; discrete `Database__*` fields are assembled with `SqlConnectionStringBuilder` so password punctuation cannot inject connection options. Existing `ConnectionStrings__ComercioPedidos` configuration remains supported outside Compose. Do not run concurrent initializers; use one release job before scaling replicas.
- `SEED_DEMO_DATA=false` by default. Explicitly setting it to `true` seeds only an empty business database, in a transaction: three fictional products, one fictional customer, initial stock audit rows and low-stock outbox events. A repeat does not duplicate data; existing business data prevents demonstration seeding.
- `OPENAI_API_KEY` is optional; empty uses deterministic drafting. Compose leaves outgoing webhooks disabled and Mercado Pago credentials empty, keeping payments simulated. Configure real integrations separately through deployment secrets and approved callback URLs.
- `.env.example` contains **no passwords or keys**. `.env` and variants are ignored and excluded from build contexts. Environment secrets can still be inspected by Docker administrators; use the hosting secret manager for production. Avoid publishing expanded `docker compose config` output; `--quiet` validates without printing values.
- SQL Server **Developer** is the local/test default, not a production license. Set `MSSQL_PID` to an appropriately licensed edition for production. The internal self-signed SQL certificate is trusted for this private local Compose network; hosted SQL should use proper certificate validation.
- Only Nginx's configured `PROXY_IP` is trusted for forwarding. Its config overwrites client-supplied forwarding headers. If the subnet conflicts, change `COMPOSE_SUBNET` and `PROXY_IP` together. The API defaults to HTTPS redirection outside Development/Testing; Compose explicitly disables it for the internal HTTP hop/local example. Configure TLS and the trusted HTTPS edge before public exposure rather than blindly trusting forwarded headers.

Useful operations:

```sh
docker compose logs -f api
# Repeat migrations/login setup and opt-in seed after a database/image change:
docker compose run --rm initialize
docker compose up --build -d
# Stop while preserving SQL data:
docker compose down
```

`sql-data` persists the database. Changing a password in an environment file does not, by itself, rotate the existing SQL `sa` password. Coordinate administrator password rotation with SQL Server; the initializer updates the application login when supplied valid migration credentials. `docker compose down -v` deletes data and is used only for isolated CI cleanup.

### Health, correlation and rate limits

| Endpoint / feature | Behavior |
| --- | --- |
| `GET /health/live` | Anonymous, uncached 200 while the request pipeline is live; never contacts SQL Server |
| `GET /health/ready` | Anonymous, uncached 200 with a database connection; 503 on an unavailable database; status-only JSON without connection/exception details |
| Nginx `GET /healthz` | Checks the static Web server independently |
| `X-Correlation-ID` | Returned on successful and error responses; a single safe ASCII value of 1–64 letters/digits/`._-` is accepted, otherwise a fresh identifier is generated |
| Error correlation | `ProblemDetails` includes `correlationId`; the existing `traceId` and client-compatible `mensaje` remain available |

Correlation IDs flow through structured logging scopes and request-completion logs. Logs omit query strings, bodies, bearer tokens and credentials. Compose enables JSON console logging with scopes; CORS exposes `X-Correlation-ID`, `Retry-After` and the existing `Content-Disposition`. Correlation IDs are caller-controlled support references, not identity credentials.

`AddRateLimiter` keeps the existing named AI/payment policies and adds an authentication perimeter for **unauthenticated requests to protected `/api` routes**, plus the `/api/auth` namespace if a token endpoint is ever added. No new login endpoint is introduced. Public payment callbacks keep their existing dedicated IP limit. Health checks are exempt.

| Configuration | Default |
| --- | --- |
| `RateLimiting__AiDraftPermitLimit` | 10 requests per authenticated subject per window |
| `RateLimiting__AuthenticationPermitLimit` | 30 protected anonymous/auth-namespace requests per IP per window |
| `RateLimiting__WindowSeconds` | 60 seconds |
| Payment webhook / payment simulation | Existing 120/IP and 20/subject per minute, respectively |

All quotas are fixed-window, queue-free and **per API instance**, resetting on restart. Rejections return **429 `application/problem+json`**, a useful title/detail, correlation and `Retry-After` seconds. JWT authentication runs before subject-based quotas; use your gateway/identity provider to throttle token validation/issuance before it reaches the API, and use an appropriate shared edge quota when scaling horizontally. Do not trust arbitrary `X-Forwarded-For` values or treat these in-memory limits as a distributed abuse-control system.

CI's `tests/compose-smoke.py` verifies real SQL migrations, repeatable seed, non-admin runtime login, SPA fallback, Nginx/API health, correlation propagation and 429 behavior even when a caller spoofs forwarded addresses. New xUnit integration tests cover health dependency isolation, sanitized readiness failure, correlation validation/error propagation, quota partitioning and seed repeatability.

## Screenshots Gallery

1440×1080, scale 1, fictional data in the explicit browser-only showcase. These captures do not execute SQL or real payment verification. [Provenance and reproduction](docs/screenshots/README.md).

### Catalog and checkout

Stock-aware quantities and a reviewable order total. Creation reserves session stock atomically.

![Catalog and checkout](docs/screenshots/01-catalog-and-order-flow.png)

### Order management

Customer, date and status filters with discrete semantic badges.

![Order management](docs/screenshots/02-orders-management-filters.png)

### Order timeline

State transitions and the fictional responsible operator, mirrored from the transactional API workflow.

![Order timeline](docs/screenshots/03-order-status-timeline.png)

### Inventory ledger

Low-stock signals, reasoned manual adjustments and before/after quantities.

![Inventory ledger](docs/screenshots/04-inventory-stock-movements.png)

### Stock availability

Available, low-stock and out-of-stock catalog items.

![Stock availability](docs/screenshots/05-catalog-stock-availability.png)

### Preview order drafts

Local deterministic parsing, a 400-character scope guard and stock warnings before checkout. No provider calls or direct writes.

![Preview order drafts](docs/screenshots/05-ai-order-drafting.png)

### Operational reports

Dynamic session KPIs, product comparisons and real CSV/XLSX downloads. Calculation details are available on demand.

![Operational reports](docs/screenshots/06-operational-reports.png)

### Simulated checkout

A pending payment with simulation controls. Actual server HMAC/reverse-fetch behavior is tested separately.

![Simulated checkout](docs/screenshots/07-payments-and-receipts.png)

### Approved simulation and PDF

Approval updates the order and unlocks a downloadable, client-generated non-fiscal PDF receipt. No real charge.

![Approved simulation and PDF](docs/screenshots/10-approved-payment-and-receipt.png)

### Dark operational reports

The same neutral, high-contrast reporting interface in dark mode.

![Dark operational reports](docs/screenshots/08-dark-operational-reports.png)

### Dark Preview assistant

Preview notice and reviewed stock warnings remain readable in dark mode.

![Dark Preview assistant](docs/screenshots/09-dark-ai-copilot.png)

## Getting Started

### Prerequisites

- .NET SDK **10.x** and Node.js **22.x** with npm.
- SQL Server, or **SQL Server Express LocalDB on Windows**, with permission to create/update a development database.
- Git and the pinned EF CLI restored from `.config/dotnet-tools.json`.
- For native Mobile: a device/development build or emulator compatible with Expo SDK 57. Web export does not require native build tools; an iOS simulator requires macOS.

Commands use PowerShell and start at the repository root unless a `Set-Location` command says otherwise. Stages 1–6 and the UI refresh are integrated in `main`.

### 1. Restore Dependencies and Configure SQL Server

```powershell
git clone https://github.com/HiroNk11/Proyecto-BackEnd-BaseDeDatos-FrontEnd.git
Set-Location Proyecto-BackEnd-BaseDeDatos-FrontEnd
git switch main

$api = 'ComercioPedidos/backend/ComercioPedidos.API'
dotnet restore ComercioPedidos/backend/ComercioPedidos.slnx --force
dotnet tool restore

# Windows LocalDB example; replace with your development SQL Server connection.
$env:ConnectionStrings__ComercioPedidos = 'Server=(localdb)\MSSQLLocalDB;Database=ComercioPedidosLocal;Integrated Security=true;TrustServerCertificate=true'
dotnet user-secrets set 'ConnectionStrings:ComercioPedidos' "$env:ConnectionStrings__ComercioPedidos" --project $api

dotnet ef database update `
  --project ComercioPedidos/backend/ComercioPedidos.Infrastructure `
  --startup-project $api
```

The API reads User Secrets in Development. The design-time EF factory reads `ConnectionStrings__ComercioPedidos` from the environment, so keep it set while running migrations. These commands create the schema without seeding business data. Create customers/products and orders through the UI or authenticated API.

### 2. Generate a Development Token and Start the API

```powershell
dotnet user-secrets set 'Authentication:Audience' 'comerciopedidos-local' --project $api
dotnet user-secrets set 'Authentication:Issuer' 'dotnet-user-jwts' --project $api

dotnet user-jwts create --project $api `
  --name local-operator --role Admin `
  --audience comerciopedidos-local --issuer dotnet-user-jwts --valid-for 2h

$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project $api --no-launch-profile --urls http://localhost:5272
```

Copy the generated token into **Acceso de desarrollo** in the client. The tool creates signing material outside the repository and updates Development scheme settings. Keep token output, signing material and local configuration out of commits. `user-jwts` already generates `sub` from `--name`; do not add a duplicate `sub` claim. The manual token control is development-only and stores the token in memory.

API: `http://localhost:5272/api` · Development API documentation: `http://localhost:5272/swagger`

For a customer token, use `--role Cliente --claim cliente_id=<existing-customer-id>` instead of `--role Admin`. The identity provider must bind that identity to a single valid customer record. The administrative customer directory and inventory operations require staff permissions.

### 3. Start Web

In a second terminal, from the repository root:

```powershell
Set-Location ComercioPedidos/frontend
npm ci --ignore-scripts
$env:VITE_API_URL = 'http://localhost:5272/api'
npm run dev -- --host localhost --port 5173 --strictPort
```

Open `http://localhost:5173`. The configured development CORS origin is `http://localhost:5173`; explicitly add other browser origins to `Cors:AllowedOrigins`. `VITE_API_URL` is a public API address, never a place for a token or signing key.

### 4. Start Mobile

In another terminal, from the repository root:

```powershell
Set-Location comercio-pedidos-mobile
npm ci --ignore-scripts
$env:EXPO_PUBLIC_API_URL = 'http://localhost:5272/api'
npm run web
# Or start the device/emulator workflow:
# npm start
```

For a physical device, replace `localhost` with the development machine's reachable LAN address and bind the API to that interface. An Android emulator typically reaches the host through `10.0.2.2`. Configure CORS for any additional browser origin; native network access and platform HTTP/HTTPS restrictions must also be satisfied. Install SDK-compatible native dependencies with `npx expo install`.

### Production Identity Configuration

Use your deployment secret/configuration provider for:

```text
ConnectionStrings__ComercioPedidos
Authentication__Authority   # HTTPS discovery authority
Authentication__Audience
Authentication__Issuer      # Explicit issuer when required
Cors__AllowedOrigins__0     # Exact allowed Web origin
```

| Concept | Exact token role value |
| --- | --- |
| Administrator | `Admin` |
| Operator | `Operador` |
| Customer | `Cliente` |

Role claims use `role`; customer ownership uses `cliente_id`. Integrate the chosen OIDC SDK through `setAccessTokenProvider` in Web `src/services/http.ts` or Mobile `src/services/authorizedFetch.ts`. This repository validates access tokens; it does not implement a production identity provider, hosted login or refresh-token flow.

## Testing & Builds

From the repository root:

```powershell
dotnet build ComercioPedidos/backend/ComercioPedidos.slnx --no-incremental -warnaserror
dotnet test ComercioPedidos/backend/ComercioPedidos.slnx --no-build

# Windows: integration tests with isolated SQL Server LocalDB databases.
$env:COMERCIO_TEST_SQL_SERVER = '(localdb)\MSSQLLocalDB'
dotnet test ComercioPedidos/backend/ComercioPedidos.slnx --no-build
Remove-Item Env:COMERCIO_TEST_SQL_SERVER
```

There are **212 .NET test cases**: 57 unit and 155 integration cases passed on real SQL Server/LocalDB (209 existing + 3 synchronized five-request races). The SQLite lane explicitly skips the eight SQL Server-only facts; it does not establish SQL Server concurrency guarantees. Test factories create uniquely named temporary databases and remove them afterward. Earlier stage-specific verification sections retain their historical milestone counts.

In **each client directory**:

```powershell
npm run typecheck
npm run lint
npm run build
```

In `ComercioPedidos/frontend`, `npm test` runs **25 client-core tests** across both clients. Expo's build exports Android, iOS and Web bundles; it does not create signed APK/IPA artifacts or replace device testing.

For Playwright regression checks, start Web on **4175** and Expo Web on **8087**, then run `npm run test:ux` from the Web directory. These tests use controlled HTTP fixtures and Chrome; they do not seed a real deployment. See [client test instructions](UX-ETAPA2.md) for server commands. The screenshots above were captured separately against the real local API.

GitHub Actions validates backend builds/tests with SQLite and Windows LocalDB, plus type checks, strict lint and builds for both clients.

## API Guide

| Operation | Endpoint | Access |
| --- | --- | --- |
| List / create / inspect orders | `GET/POST /api/pedidos`, `GET /api/pedidos/{id}` | Staff; customers only within their ownership |
| Confirm / prepare / ship / deliver | `PUT /api/pedidos/{id}/confirmar`, `/preparar`, `/enviar`, `/entregar` | `Admin`, `Operador` |
| Read-only AI draft | `POST /api/pedidos/borrador-ia` | Staff or owning customer |
| Cancel and release stock | `PUT /api/pedidos/{id}/cancelar` | Staff or the owning customer |
| Audited inventory adjustment | `POST /api/productos/{id}/ajustes-stock` | `Admin`, `Operador` |
| Paginated stock history | `GET /api/productos/{id}/movimientos-stock` | `Admin`, `Operador` |
| Replenishment alerts | `GET /api/productos/stock-bajo` | `Admin`, `Operador` |

API state values remain `Pendiente`, `Confirmado`, `EnPreparacion`, `Enviado`, `Entregado` and `Cancelado`. Inventory adjustments accept `tipoMovimiento` (`Ingreso` or `AjusteManual`), a signed nonzero `cantidad`, a mandatory `motivo` and an optional product `version`. History preserves legacy names while adding `tipoMovimiento`, `usuarioId`, `fechaUtc` and `stockNuevo`. See [Stage 3 contracts and migration notes](ETAPA3.md) for details.

## FinOps / Costos

[Default-safe external services, offline operation and hosting limits / Proveedores externos, ejecución offline y límites de hosting](FINOPS.md).

Explicit billing opt-in / Habilitación explícita de consumo: `AiAssistant__EnableExternalProvider=true` (LLM), `MercadoPago__EnableExternalProvider=true` (payments/pagos). Defaults: false; never enable in CI.

## Operational UI and static interactive showcase

The public [browser demo](https://nicolas-giron-comerciopedidos-demo.nicogiron09.chatgpt.site/) runs the same React screens with an explicitly enabled, in-memory Axios adapter. It never contacts the API, OpenAI, Mercado Pago, OIDC or a webhook receiver. Reload resets fictional session data. The standard API build retains authentication and never silently falls back to demo data on errors.

Try stock-aware creation/cancellation, Preview drafts with the 400-character scope guard, dynamic KPIs and real CSV/XLSX downloads, simulated Checkout Pro approval and a downloadable non-fiscal PDF receipt. These are client-side simulations, not evidence that SQL transactions or payment verification execute in a static host. The backend retains all 209 tests and the FINOPS.md opt-in policies.

The gallery has been regenerated at **1440×1080, scale 1**, using this browser-only scenario. Flat 1px borders, 6px corners, tabular values and neutral light/dark surfaces replace elevation and decorative copy. See [showcase setup and deployment](docs/SHOWCASE.md) and [capture provenance](docs/screenshots/README.md).

`.github/workflows/showcase.yml` builds and tests the static showcase on PRs, and deploys GitHub Pages only from main after merge. Repository Pages is configured for GitHub Actions. The existing Sites URL is published separately from tested source; a GitHub push does not automatically update that hosting account. Both outputs are static and require no paid provider.
