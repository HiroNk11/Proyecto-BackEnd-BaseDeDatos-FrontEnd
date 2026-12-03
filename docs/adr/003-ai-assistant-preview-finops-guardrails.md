# ADR 003 — Read-only AI Preview and FinOps / IA Preview de solo lectura y FinOps

Status / Estado: accepted. Date / Fecha: 2026-12-03.

## Context / Contexto

Natural-language drafts help operators, but untrusted text and nondeterministic model output must never authorize orders, invent prices, mutate stock or accidentally incur provider charges.

Los borradores facilitan la carga, pero el texto y la salida del modelo no deben autorizar pedidos, inventar precios, modificar stock ni activar gastos por accidente.

## Decision / Decisión

Default `AiAssistant:Mode` to `Preview`; `Disabled` returns 503 ProblemDetails. Apply the 400-character bound, control-character validation and heuristic scope/injection guard before parser/provider invocation. Require order intent/catalog relevance. Keep the experimental security-review notice visible in Web/Mobile.

Preview es el valor inicial; Disabled devuelve 503. Validar 400 caracteres, controles e intención comercial antes del parser. Mantener el aviso experimental pendiente de auditoría.

The parser contract produces candidate items only. With no explicit `AiAssistant:EnableExternalProvider=true`, a missing key or Provider=Fallback, use the local deterministic parser. A key alone cannot activate OpenAI. The optional provider uses a strict JSON schema, treats user input as data and receives the bounded active catalog, never database write capability. Refresh catalog reads after parsing; validate IDs/active status, quantities and real prices/stock deterministically. Return warnings, never reserve inventory. Users confirm through the ordinary transactional order endpoint. Outbox/payments have separate opt-ins and remain disabled/simulated by default.

El parser solo propone ítems. Sin opt-in explícito se usa fallback local; una clave heredada no activa OpenAI. El proveedor opcional recibe esquema JSON/catálogo acotado, sin capacidad de escritura. Se relee catálogo y se validan IDs, cantidades, precios y stock reales; las advertencias no reservan inventario. La confirmación usa el flujo transaccional normal. Pagos/outbox tienen habilitaciones independientes.

## Rejected alternatives / Alternativas descartadas

Direct model-to-SQL/tool writes, model-inferred prices, key-presence activation and claims that a prompt alone prevents injection are rejected. No new paid service or dependency is needed.

Se descartan escritura IA a SQL, precios inferidos, activación por presencia de clave y confiar únicamente en un prompt. No se incorpora servicio pago ni dependencia nueva.

## Consequences / Consecuencias

Heuristics can reject valid text and miss novel attacks; Preview remains experimental pending cybersecurity review. Schema validation is not authorization, and availability can change before confirmation. The deterministic transaction still decides stock. `$0` means default external-provider consumption, not a guarantee about hosting/account subscriptions. Tests/benchmarks do not require API keys; installation can still download packages.

El filtro no es una garantía contra toda inyección; puede fallar o rechazar texto válido. El stock puede cambiar antes de confirmar. El costo $0 se refiere a consumo de proveedores por defecto, no a facturación de cuentas/hosting. Las pruebas no requieren claves externas.

## Code evidence / Evidencia en código

- [Scope policy](../../ComercioPedidos/backend/ComercioPedidos.Application/Rules/OrderDraftScopeGuard.cs)
- [Read-only orchestration](../../ComercioPedidos/backend/ComercioPedidos.Infrastructure/Services/OrderDraftService.cs)
- [Explicit provider selection](../../ComercioPedidos/backend/ComercioPedidos.Infrastructure/Services/ConfiguredOrderDraftParser.cs)
- [Strict provider schema/prompt](../../ComercioPedidos/backend/ComercioPedidos.Infrastructure/Services/OpenAiOrderDraftParser.cs)
- [Deterministic validator](../../ComercioPedidos/backend/ComercioPedidos.Application/Rules/OrderDraftValidator.cs)
- [Preview tests](../../ComercioPedidos/backend/tests/ComercioPedidos.IntegrationTests/AiPreviewTests.cs), [FinOps tests](../../ComercioPedidos/backend/tests/ComercioPedidos.IntegrationTests/FinOpsTests.cs) and [policy](../../FINOPS.md)
