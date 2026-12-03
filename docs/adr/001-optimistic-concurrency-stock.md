# ADR 001 — Optimistic stock concurrency / Concurrencia optimista de stock

Status / Estado: accepted. Date / Fecha: 2026-12-03.

## Context / Contexto

Several customers can read the same last unit. A preflight stock check alone cannot prevent overselling or orphaned orders/audit records.

Varios clientes pueden leer la última unidad simultáneamente. Validar disponibilidad antes de escribir no evita por sí solo la sobreventa ni los registros parciales.

## Decision / Decisión

Use an EF transaction for the order, detail snapshots, stock reservation, stock ledger, initial state history and optional idempotency record. `Producto.Stock` and `Producto.Version` are concurrency tokens; `Pedido.Estado` and `Pedido.Version` also participate in optimistic updates. `PrepareVersions` assigns a new GUID on each insert/update. **These are application-managed GUID tokens, not SQL Server `rowversion` / `[Timestamp]` columns.** A stale update affects zero rows and raises `DbUpdateConcurrencyException`; disposal rolls back the entire losing transaction. Domain insufficient-stock and concurrency conflicts become HTTP 409 ProblemDetails.

La transacción incluye pedido, detalles, reserva, movimientos, historial e idempotencia opcional. Stock/estado y versiones GUID detectan escrituras obsoletas; no son columnas SQL `rowversion`. Una operación perdedora revierte todos sus efectos y devuelve 409 controlado.

## Rejected alternatives / Alternativas descartadas

- Check-then-write without a token/transaction: races and partial state. / Validación previa sin token/transacción: carreras y estado parcial.
- In-process locks: do not coordinate multiple API instances. / Locks locales: no coordinan varias instancias.
- Introduce native rowversion, global serializable locking or new infrastructure for this task: unnecessary schema/behavior change; not the current implementation. / Cambiar esquema o bloqueo global en esta tarea: fuera del alcance de documentar y verificar lo existente.

## Consequences / Consecuencias

Clients must refresh after 409; the server does not blindly retry a stock mutation. All writers must preserve the token/transaction convention. This is row-level optimistic protection, not distributed exactly-once processing. The five-way last-unit SQL test forces separate requests to complete the product read before continuing, then requires exactly one 201, four RFC 7807 409s, stock zero, one reservation and no losing-order history/outbox residue.

El cliente debe refrescar ante 409. Todos los escritores deben respetar tokens y transacciones. La carrera SQL de cinco peticiones exige un único 201, cuatro conflictos 409, stock cero y ausencia de efectos parciales; no implica procesamiento distribuido exactamente una vez.

## Code evidence / Evidencia en código

- [EF tokens and version assignment](../../ComercioPedidos/backend/ComercioPedidos.Infrastructure/Data/ComercioPedidosDbContext.cs)
- [Atomic creation and cancellation](../../ComercioPedidos/backend/ComercioPedidos.Infrastructure/Services/PedidoService.cs)
- [Stock ledger](../../ComercioPedidos/backend/ComercioPedidos.Infrastructure/Services/StockService.cs)
- [HTTP error mapping](../../ComercioPedidos/backend/ComercioPedidos.API/Exceptions/GlobalExceptionHandler.cs)
- [SQL race assertions](../../ComercioPedidos/backend/tests/ComercioPedidos.IntegrationTests/SqlConcurrencyTests.cs)
