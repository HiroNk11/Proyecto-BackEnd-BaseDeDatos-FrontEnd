# UI refresh: implementation and validation

Historical record of PR #25. The later operational styling and browser showcase are documented in [SHOWCASE.md](SHOWCASE.md); current screenshot provenance is [here](screenshots/README.md).

## Design scope

Web uses light-first indigo/slate tokens, a persisted optional dark theme, visible focus states, semantic badges and tabular figures. The responsive shell includes an accessible theme toggle and a presentation-only JWT role badge. Catalog references, a sticky checkout summary, editable AI copilot, order progress, audit timeline, payment actions and reporting exports share the same visual identity. Lightweight SVG empty states and skeletons complement the existing loading/error handling.

Expo shares the light palette, readable status badges and comfortable touch controls. Its Web navigation now has a document title and the required tablist parent. Native dark mode is not enabled in this iteration.

Backend source, API contracts, token adapters and business rules are unchanged. Existing accessible action names and test selectors are retained. The decorative stepper does not duplicate the existing accessible status badge. Desktop reports place exports above comparison panels visually; the original DOM/keyboard order is retained.

## Validation

- Backend: build with warnings treated as errors; **189/189 tests** (56 unit, 133 integration), including SQL Server LocalDB checks.
- Web: lint with warnings denied, TypeScript, production build and **25/25 shared client tests**.
- Expo: lint with zero warnings, TypeScript and Android/iOS/Web production exports.
- Existing Playwright suites: Web/Expo session recovery, validation, checkout, lifecycle, inventory, AI/idempotency, reports/downloads and simulated payments/PDF flows.
- Additional Web axe checks: **18 scenarios**, zero WCAG A/AA violations and zero page errors, covering captured light/dark pages/dialogs and the 390px responsive catalog. The dark preference survives reload.
- Expo Web authenticated 390px catalog: zero axe A/AA violations. Physical-device VoiceOver/TalkBack and native gesture testing remain recommended.
- Ten official PNGs: **1440 × 1080, device scale factor 1**. All README image references were checked. Automated accessibility results apply to the visited scenarios, not every possible application state.

`@axe-core/playwright` is development-only; no runtime dependency was added. Sanitized Web results are in [ui-accessibility.json](ui-accessibility.json).

## Reproduce visual checks

Start the API on port 5272 against a **disposable, demo-seeded local database**, configure JWT validation as documented in the main README and start Vite at `http://127.0.0.1:4175`. The script creates fictional customers, products, orders and stock history through real API requests. Do not use a shared development database.

PowerShell from the repository root:

```powershell
$env:UI_WEB_URL = 'http://127.0.0.1:4175'
$env:UI_API_URL = 'http://localhost:5272/api'
$env:COMERCIO_UI_TOKEN = '<temporary-local-admin-jwt>'
$env:COMERCIO_UI_ALLOW_SEED = '1'
node tests/ui-polish.cjs
# After reviewing preview output, optionally overwrite official screenshots:
$env:UI_CAPTURE = '1'
node tests/ui-polish.cjs
```

The API URL must be loopback. The ignored `.ux-artifacts/ui-polish/dataset.json` reuses the isolated dataset; remove it when switching databases. Preview images and diagnostic reports are ignored. Never commit tokens.

For Expo Web, start Metro at `http://localhost:8087` with `EXPO_PUBLIC_API_URL=http://localhost:5272/api`, allow that origin in API CORS and run `node tests/ui-mobile-polish.cjs` with the same temporary token.

Stop servers, remove temporary token output and drop only the disposable database afterwards. The public hosted demo is separate and is not redeployed by this PR.
