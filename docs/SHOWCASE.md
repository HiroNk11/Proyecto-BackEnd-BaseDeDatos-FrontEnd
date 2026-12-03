# Operational UI and browser showcase

[English](#english) · [Español](#español)

## English

The real React client and the static showcase use the same screens and API contracts. `vite --mode showcase` explicitly installs a browser-local Axios adapter **before React mounts** and uses hash routing for refresh-safe static hosting. The normal build excludes the demo store; API/authentication failures never activate it. No fake JWT, production bypass, external AI key or payment credential is needed.

### Try locally

From `ComercioPedidos/frontend`:

```sh
npm ci --ignore-scripts
npm run dev -- --mode showcase --host 127.0.0.1 --port 4188 --strictPort
# Production package:
npm run build:showcase
npm run preview -- --host 127.0.0.1 --port 4188 --strictPort
```

Use either dev or preview, not both on the same port. Browser data is in memory only; reload and **Restablecer demo** restore the initial scenario. The only persisted preference is the existing light/dark theme. Do not enter personal or payment information.

### Interactive scope

- Seven fictional products, four customers and six seeded order states. Existing forms also support catalog/customer edits and stock adjustments.
- Creation validates all lines before changing any stock. Reservations and cancellation releases create local stock/history entries. Duplicate products are aggregated; identical `Idempotency-Key` retries return the original order and changed payloads conflict.
- Deterministic Spanish catalog matching handles quantities, accents, plurals, sizes/colors, conservative typos and ambiguous candidates. Drafting is read-only; duplicate requested quantities are checked together. Review/correct the draft before checkout.
- Reports are calculated from current browser orders and historical line prices, using the same operational Confirmado/Entregado sales definition and inclusive UTC ranges. Stock alerts use current active products. Turnover is a simplified audited available-unit measure, not accounting inventory turnover.
- CSV has UTF-8 BOM, quoting and formula-safe untrusted text. XLSX is a real ZIP/SpreadsheetML workbook with numeric cells, inline text rather than formulas, frozen headings and auto-filter. Both inventory and order exports download actual files.
- Simulated Checkout Pro preparation/approval confirms a pending order once without deducting stock again. It performs **no server HMAC, reverse-fetch, provider API call or real charge**. Those remain real backend capabilities, tested separately.
- Client PDF 1.4 receipts contain real session order lines/payment state and explicit DEMO / NON-FISCAL labels. They use built-in Courier/WinAnsi, escape input and paginate long orders. Unsupported characters outside this Western character set are replaced with `?`; this small showcase generator does not replace the backend's embedded-font PDFsharp service. PDFs are not fiscal invoices or Mercado Pago-issued receipts and are not claimed to meet PDF/UA.

The showcase does not implement JWT/OIDC enforcement, server RBAC, distributed concurrency, SQL transactions, durable audit/outbox delivery, real payments or production reconciliation. All visitors simulate the same staff capabilities in their own independent session. The deployed application's guarantees belong to the .NET/SQL implementation; browser demos are editable client state, not security boundaries.

### Hosting and source of truth

`.github/workflows/showcase.yml` builds/deploys only the static Web showcase on matching pushes to **main**, or manual dispatch. Pages is configured to use GitHub Actions. The workflow becomes effective after this PR is merged; this PR does not merge itself or deploy the backend.

Pages target: `https://hironk11.github.io/Proyecto-BackEnd-BaseDeDatos-FrontEnd/`. `VITE_BASE_PATH` is set to that project path. Asset URLs and hash routing work without a server rewrite.

The existing `chatgpt.site` demo remains a separately published **Sites mirror**, using the existing project/audience. Its publication is manual through Sites and is not automatically bound to GitHub Actions. To refresh it, copy the tested Web source from the selected GitHub commit into the existing Sites checkout, preserve `.openai/hosting.json`, build with showcase mode, push/package that exact source and save/deploy the returned version with Sites. Never place short-lived Sites credentials in this repository or GitHub Actions. The mirror records its GitHub source revision in its README.

### Validation

```sh
# Existing 25 core cases and new 9 browser-engine/file cases:
npm test --prefix ComercioPedidos/frontend
npm run test:showcase --prefix ComercioPedidos/frontend
# With showcase server at 4188:
node tests/showcase-flow.cjs
node tests/showcase-browser.cjs
# Overwrite official viewport captures only after preview review:
# PowerShell: $env:UI_CAPTURE='1'
node tests/showcase-browser.cjs
node tests/showcase-flow.cjs
```

`UI_WEB_URL` can target another showcase URL. Flow tests use actual DOM interactions and downloads, with **zero API requests**, no HTTP mocking and no credentials. The screenshot/axe script covers 18 light/dark and responsive scenarios at scale 1; official desktop PNGs are 1440×1080. Diagnostics and sample files are ignored under `.ux-artifacts/showcase/`. See [sanitized results](showcase-accessibility.json) and [capture provenance](screenshots/README.md).

The real API regression helper remains `tests/ui-polish.cjs`, with its own isolated SQL/token requirements. Existing Playwright suites run against normal Web (4175) and Expo Web (8087). Backend evidence remains 189 SQL Server cases; the new demo tests are additional and do not change that count.

## Español

La demo reutiliza las mismas pantallas React mediante un adaptador local activado **solo con `--mode showcase`**, antes de montar React. Usa rutas hash para hosting estático. El build normal mantiene la API real y no activa datos ficticios ante errores de red o sesión. No necesita claves, JWT ficticios ni bypass del backend.

### Uso y alcance

Desde `ComercioPedidos/frontend`, ejecutar `npm run dev -- --mode showcase --host 127.0.0.1 --port 4188 --strictPort`. Para producción: `npm run build:showcase` y `npm run preview`. Usar un solo servidor por puerto.

- Catálogo, clientes, seis estados de pedidos, reservas/liberaciones de stock, ajustes con motivo e historial funcionan con datos ficticios en memoria.
- El asistente local reconoce cantidades/variantes y advierte ambigüedad o falta de stock. No modifica inventario: el usuario revisa y confirma por checkout.
- Los reintentos idénticos con la misma clave no duplican el pedido; un contenido diferente genera conflicto. Esto es una simulación en una pestaña, no concurrencia entre servidores.
- Los KPIs reaccionan a los pedidos de la sesión y las exportaciones descargan CSV y XLSX reales. CSV incluye BOM y protección contra fórmulas; XLSX conserva números y texto sin fórmulas. Los filtros utilizan días UTC inclusivos y la definición operativa de ventas Confirmado/Entregado.
- Preparar Checkout Pro y simular acreditación confirma el pedido sin otro descuento de stock. **No hay cobros, HMAC del servidor, reverse-fetch ni llamadas reales a Mercado Pago.**
- El PDF cliente es válido, paginado y no fiscal, con etiquetas de demostración. Usa Courier/WinAnsi para caracteres occidentales; otros caracteres se sustituyen por `?`. No reemplaza el servicio PDFsharp del backend ni se presenta como PDF/UA, factura ARCA o comprobante del proveedor.
- Recargar o **Restablecer demo** reinicia todos los datos; solo persiste la preferencia de tema. No introducir datos personales ni de pago.

JWT/OIDC, RBAC real, SQL, concurrencia distribuida, outbox durable y verificación de pagos siguen siendo capacidades del backend, no del showcase. Cada visitante opera un escenario independiente con permisos simulados de operador.

### Publicación y pruebas

`showcase.yml` publicará la versión estática desde `main` en GitHub Pages cuando se fusione el PR. Pages ya está configurado con origen GitHub Actions; el PR no fusiona ni despliega la API. La URL Sites existente es un espejo publicado por separado, no una vinculación automática a una rama. Su README identifica el commit de GitHub usado para la publicación. Nunca copiar credenciales temporales de Sites a GitHub.

Los comandos de validación anteriores ejecutan 25 pruebas existentes y 9 nuevas del motor/archivos. `showcase-flow.cjs` verifica operaciones y descargas sin mocks HTTP, credenciales ni solicitudes a API. `showcase-browser.cjs` comprueba 18 escenarios axe en claro/oscuro y responsive; `UI_CAPTURE=1` actualiza capturas de 1440×1080, escala 1. La suite backend sigue teniendo 189 casos SQL; estos tests de demo son adicionales. El helper con API real sigue disponible por separado.

## Preview / Testing controls and release provenance

The assistant remains experimental, pending cybersecurity audit. Its local scope guard rejects instruction/code/general-query patterns, invisible control characters and input over 400 characters before matching products. It is a conservative heuristic, not a complete prompt-injection defense. No external parser exists in the showcase bundle. Server FINOPS opt-ins remain false and backend authorization is unchanged.

The GitHub Pages workflow uses standard Ubuntu runners, per-ref cancellation, bounded jobs and one-day artifact retention. PRs test the prefixed static URL without deployment; pushes to main publish the static build. The existing Sites demo is a separate publication of the same tested frontend source. No new hosting account or paid service is provisioned.

ES: Preview sigue siendo experimental y requiere auditoría de ciberseguridad. El filtro local rechaza instrucciones/código/consultas ajenas, controles invisibles y más de 400 caracteres; es heurístico. El showcase no incorpora un proveedor externo. GitHub Pages publica desde main tras el merge; Sites conserva una publicación independiente del mismo frontend probado.
