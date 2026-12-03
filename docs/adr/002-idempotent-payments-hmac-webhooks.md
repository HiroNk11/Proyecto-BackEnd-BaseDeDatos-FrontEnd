# ADR 002 — Idempotent payments and HMAC webhooks / Pagos idempotentes y webhooks HMAC

Status / Estado: accepted. Date / Fecha: 2026-12-03.

## Context / Contexto

Checkout retries, duplicate callbacks and unavailable downstream receivers must not reserve stock twice, trust a browser payment claim or lose committed events.

Los reintentos, callbacks duplicados y receptores caídos no deben duplicar reservas, confiar en pagos declarados por el navegador ni perder eventos confirmados.

## Decision / Decisión

Order creation optionally claims a unique `(UsuarioId, IdempotencyKey)` record within the stock transaction. A canonical request hash distinguishes a replay (same order ID) from a changed payload (409). Payment preference creation uses a persisted per-order payment record/correlation, unique indexes and a conditional database lease (the gateway call is outside a long SQL transaction); the gateway sends the persisted correlation as `metadata.order_payment_key`. Stock was already reserved by order creation and is never deducted again for checkout.

La creación opcionalmente reclama una clave única por usuario y hash canónico: repetir devuelve el mismo pedido; cambiar el cuerpo devuelve 409. La preferencia se relaciona con un pago persistido y correlación persistida enviada como metadata a la pasarela. Pagar no vuelve a descontar stock.

Verify the Mercado Pago HMAC-SHA256 signature over its defined data-id/request-id/timestamp manifest before reverse-fetching the payment. Ignore browser/body status claims; validate provider ID, amount, currency, external reference, correlation and mode. Claim a unique `NotificationKey` (provider/mode/payment/status) **before reading order/payment under the write transaction**. Commit the verified append-only callback audit, payment state, order transition/history and resulting outbox event atomically. Duplicate callbacks return 200 after the winner commits; distinct delivery request IDs still deduplicate the same payment/status.

Verificar firma antes de consultar la pasarela, contrastar identidad/importes/referencias y reclamar la clave única antes de leer pedido/pago dentro de la transacción. Auditoría, estado, historial y outbox se confirman juntos. Distintos IDs de entrega no duplican el mismo pago/estado.

The outbox worker uses database leases, bounded retries and optional `X-Webhook-Signature` HMAC. Delivery is **at least once**, not end-to-end exactly once: n8n/receivers must deduplicate `EventId`. Dispatch is disabled by default; tests use only local fake gateways/handlers. Real payments require the separate explicit opt-in in [FINOPS](../../FINOPS.md).

Outbox usa leases, reintentos acotados y firma opcional; la entrega puede repetirse y el receptor debe deduplicar EventId. Está deshabilitado por defecto; las pruebas no llaman a proveedores reales.

## Rejected alternatives / Alternativas descartadas

Trust redirect/body success, keep deduplication only in memory, or synchronously call n8n inside the order transaction: these permit forgery, multi-instance duplicates or receiver outages aborting business commits.

Confiar en el redirect/cuerpo, deduplicar solo en memoria o invocar n8n dentro de la transacción permite fraude, duplicados entre instancias o acoplamiento a caídas externas.

## Consequences / Consecuencias

Unique constraints are part of correctness, not a cache optimization. The current preference adapter does not send a provider `X-Idempotency-Key` header: correlation metadata is not remote idempotency. An expired lease or lost provider response can leave extra remote preferences; these offline races prove local persisted effects, not exactly-once charging by an external provider. Duplicate delivery may repeat reverse-fetch, but must not repeat persisted business effects. Signature verification is not a blanket freshness/replay guarantee; durable notification keys supply replay deduplication. Refunds/chargebacks and approved payments after cancellation require explicit review, not an automatic-refund claim. The five-way SQL tests assert one idempotent order/reservation and one verified payment audit/confirmation/outbox event.

Los índices únicos forman parte de la corrección. El adaptador actual no envía X-Idempotency-Key al proveedor: la metadata no garantiza idempotencia remota. Una respuesta perdida o lease vencido puede dejar preferencias remotas adicionales; las carreras verifican efectos locales, no cobros externos exactamente una vez. Puede repetirse la consulta al proveedor, no el efecto persistido. La firma no certifica frescura universal; las claves durables deduplican. Reembolsos/cancelaciones requieren revisión explícita.

## Code evidence / Evidencia en código

- [Order idempotency](../../ComercioPedidos/backend/ComercioPedidos.Infrastructure/Services/PedidoService.cs)
- [Payment transaction and reconciliation](../../ComercioPedidos/backend/ComercioPedidos.Infrastructure/Services/PagoService.cs)
- [Signature manifest](../../ComercioPedidos/backend/ComercioPedidos.Application/Rules/MercadoPagoSignature.cs)
- [Provider key and opt-in](../../ComercioPedidos/backend/ComercioPedidos.Infrastructure/Services/MercadoPagoCheckoutGateway.cs)
- [Unique indexes](../../ComercioPedidos/backend/ComercioPedidos.Infrastructure/Data/ComercioPedidosDbContext.cs)
- [Outbox generation](../../ComercioPedidos/backend/ComercioPedidos.Infrastructure/Data/OutboxTracking.cs) and [dispatcher](../../ComercioPedidos/backend/ComercioPedidos.Infrastructure/Services/OutboxDispatcher.cs)
- [SQL races](../../ComercioPedidos/backend/tests/ComercioPedidos.IntegrationTests/SqlConcurrencyTests.cs) and [payment verification tests](../../ComercioPedidos/backend/tests/ComercioPedidos.IntegrationTests/PaymentTests.cs)
