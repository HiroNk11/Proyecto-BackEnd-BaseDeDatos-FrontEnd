# Architecture decisions / Decisiones de arquitectura

Status: accepted — records of the implementation on main, not proposals for new infrastructure. / Estado: aceptadas; documentan la implementación existente, sin proponer infraestructura nueva.

| ADR | Decision / Decisión |
| --- | --- |
| [001](001-optimistic-concurrency-stock.md) | Optimistic stock concurrency and atomic orders / Concurrencia optimista y pedidos atómicos |
| [002](002-idempotent-payments-hmac-webhooks.md) | Idempotent payments, authenticated callbacks and transactional outbox / Pagos idempotentes, callbacks autenticados y outbox |
| [003](003-ai-assistant-preview-finops-guardrails.md) | Read-only AI Preview and explicit external-provider opt-in / IA Preview de solo lectura y proveedores opt-in |

The SQL races use five HTTP requests, five independent request DbContexts and a test-only async SQL-read rendezvous before writes. They run on real SQL Server/LocalDB, not SQLite or mocked stock. The payment gateway is an in-process fake: no paid calls. Each factory creates, migrates and deletes only its own `ComercioTests_<guid>` database.

Las carreras usan cinco peticiones HTTP y cinco DbContexts independientes, sincronizados después de una lectura SQL mediante un interceptor exclusivo de tests. Se ejecutan sobre SQL Server/LocalDB real; la pasarela es ficticia y no realiza llamadas externas. Cada factory crea, migra y elimina únicamente su base efímera.

```powershell
$env:COMERCIO_TEST_SQL_SERVER = '(localdb)\MSSQLLocalDB'
$env:AiAssistant__EnableExternalProvider = 'false'
$env:MercadoPago__EnableExternalProvider = 'false'
dotnet build ComercioPedidos/backend/ComercioPedidos.slnx -warnaserror
dotnet test ComercioPedidos/backend/ComercioPedidos.slnx --no-build
# Focused race suite / Solo carreras:
dotnet test ComercioPedidos/backend/tests/ComercioPedidos.IntegrationTests --no-build --filter FullyQualifiedName~SqlConcurrencyTests
```

Requires .NET 10 and a running local SQL instance accessible through Windows integrated authentication. The existing `sql-server` CI job provisions its own LocalDB instance and runs the whole suite. Without `COMERCIO_TEST_SQL_SERVER`, SQL-only facts are explicitly skipped; SQLite results are not evidence of SQL Server concurrency. Tests assert bounded completion, controlled HTTP conflicts, final stock, unique order/payment/audit/history/outbox rows; finite executions are evidence, not a proof of all schedules.

Requiere .NET 10 y SQL local con autenticación integrada. CI ya crea su instancia LocalDB y ejecuta toda la suite. Sin la variable, los facts exclusivos de SQL se omiten explícitamente. Las ejecuciones verifican efectos persistidos y conflictos controlados, pero no prueban todos los intercalados posibles.

[Race tests](../../ComercioPedidos/backend/tests/ComercioPedidos.IntegrationTests/SqlConcurrencyTests.cs) · [Factory/cleanup](../../ComercioPedidos/backend/tests/ComercioPedidos.IntegrationTests/ApiFactory.cs) · [CI](../../.github/workflows/calidad.yml) · [FinOps](../../FINOPS.md)

## Verified result / Resultado verificado

2026-12-03: .NET build with warnings as errors passed; full LocalDB suite **212/212 (57 unit + 155 integration), zero skipped**, including all three five-request races. Client-core **25/25**, showcase core **10/10**, complete browser showcase flow and **18 axe audits with zero violations** passed. No production code, migrations, provider configuration or dependencies changed.

Compilación .NET sin errores/advertencias; 212 casos aprobados sobre LocalDB, sin omisiones. Clientes 25/25, showcase 10/10 y flujo de navegador con 18 auditorías axe sin incidencias. No se modifica código productivo, migraciones, configuración de proveedores ni dependencias.
