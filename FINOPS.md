# ComercioPedidos: FinOps and external-service policy

## English

An API key alone previously selected OpenAI or the payment gateway. External LLM and payment access now each require EnableExternalProvider=true; both default false. Compose explicitly sets both false and does not forward ambient OPENAI_API_KEY. AI Preview/scope controls from PR #29 remain intact. Mercado Pago defaults to simulation and UseSandbox=true; APP_USR credentials and live checkout are rejected outside Production. Outbox dispatch is disabled by default. SQL, storage and Compose services are local. The production Compose example requires your explicitly configured OIDC issuer; local deterministic drafts/tests do not require an external identity service.

AiAssistant__EnableExternalProvider=true and MercadoPago__EnableExternalProvider=true are separate server-only opt-ins. Production payment credentials require an actual Production host; the host overwrites the environment marker after binding. New integration tests demonstrate that ambient keys cannot initiate outbound calls. Preview controls from merged PR #29 remain mandatory; the browser showcase has no external-provider implementation.

### CI, storage and billing boundaries

Audit date: 2026-12-01. All five reviewed repositories are public. Workflows use standard Ubuntu runners; only ComercioPedidos SQL Server LocalDB validation needs a standard Windows runner. Workflows cancel superseded runs and have bounded job time. No workflow provisions a paid cloud service or a larger runner. Static build assets and diagnostic retention are kept small; do not upload node_modules, database dumps, full mobile bundles or long-lived traces.

Repository code can make paid-provider access opt-in, but cannot guarantee an account invoice of zero. GitHub account budgets/payment settings, existing cloud subscriptions, hosting contracts, domain registrations and developer connectivity/electricity are outside the repository. Public standard Actions compute is free under current GitHub terms; storage/cache quotas still apply. On private repositories, set account spending limits to block overages and monitor total shared storage. Installing dependencies and pulling container images initially require network access; offline refers to runtime/benchmarks after installation, not a disconnected package restore.

Mercado Pago now also uses APP_USR prefixes for some test credentials. We conservatively block that entire prefix outside Production as requested; use keyless simulation locally rather than assuming a prefix proves sandbox safety. Never paste credentials into a public client or commit them.

## Español

El modo predeterminado evita inferencia externa y pagos reales. En los proyectos con proveedor se exige una habilitación explícita, además de credenciales; una clave heredada por sí sola no debe activar llamadas. Los showcases y el portfolio son estáticos; las bases y archivos de desarrollo son locales. Los tests usan datos ficticios, parsers determinísticos o proveedores mock.

Los workflows usan runners estándar, cancelan ejecuciones redundantes y acotan tiempo/retención. El único runner Windows del conjunto valida LocalDB en ComercioPedidos. La instalación inicial puede descargar dependencias e imágenes; “offline” describe la ejecución posterior sin APIs de pago.

Esto no certifica una factura total de $0: no se modificaron ni verificaron los presupuestos de cuenta, suscripciones existentes, dominios ni contratos de hosting. Para repositorios privados hay que bloquear sobreconsumos en la cuenta y vigilar almacenamiento compartido. El hosting actual de las demos Sites no se presume gratuito; su salida estática es portable a GitHub Pages u otro plan gratuito compatible. APP_USR también puede identificar credenciales de prueba: se bloquea conservadoramente fuera de Production y se recomienda simulación local sin clave.

## Sources / Fuentes

- [GitHub Actions billing](https://docs.github.com/en/billing/concepts/product-billing/github-actions)
- [Mercado Pago credentials](https://www.mercadopago.com.ar/developers/en/docs/checkout-pro-preferences/create-application)
