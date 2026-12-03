# ComercioPedidos

[English](README.md) · [Español](README.es.md)

**Operación comercial, inventario transaccional y seguimiento auditado de pedidos.**

Sistema full-stack con **.NET 10, SQL Server, React + TypeScript y Expo React Native + TypeScript**. Una API compartida permite gestionar clientes, disponibilidad, pedidos, inventario, reportes y pagos con permisos explícitos y trazabilidad.

[Demo pública](https://nicolas-giron-comerciopedidos-demo.nicogiron09.chatgpt.site/) · [Seguridad](SECURITY-ETAPA1.md) · [UX](UX-ETAPA2.md) · [Inventario y ciclo de pedidos](ETAPA3.md) · [Rediseño visual](docs/UI-POLISH.md)

La demo publicada es una muestra independiente con datos ficticios; puede mostrar menos capacidades que el repositorio. Las capturas siguientes provienen de la aplicación local con API y SQL Server reales. Los pagos de demostración son simulados y los comprobantes no son fiscales.

## Capacidades de ingeniería

### Seguridad y confiabilidad

- Validación JWT/OIDC configurable: emisor, audiencia, firma y vencimiento; sin claves de producción embebidas ni bypass anónimo de desarrollo.
- RBAC: `Admin` y `Operador` gestionan operaciones; `Cliente` solo accede a pedidos propios, con `cliente_id` validado en el servidor.
- DTOs estrictos, límites y rechazo de propiedades desconocidas para prevenir datos inválidos y over-posting.
- Errores RFC 7807 `ProblemDetails`, mensajes de validación por campo y detalles internos sanitizados.

### Pedidos e inventario transaccional

```text
Pendiente → Confirmado → EnPreparacion → Enviado → Entregado
           Cancelado desde cualquier estado previo a la entrega
```

Crear un pedido reserva stock atómicamente; cancelarlo devuelve las unidades una sola vez. Confirmar/preparar/enviar no vuelve a descontar. `Entregado` y `Cancelado` son terminales. Por compatibilidad, el endpoint anterior también admite `Confirmado → Entregado`; la interfaz nueva sigue preparación y envío.

La concurrencia optimista usa **tokens GUID `Version` administrados por la aplicación**, junto con los tokens existentes de stock/estado; no es una implementación SQL `rowversion` o `[Timestamp]`. Detecta cambios intermedios incluso si el stock vuelve al mismo valor.

`MovimientoStock` conserva tipo, cantidad, stock anterior/nuevo, pedido opcional, motivo, usuario y fecha UTC; incluye stock inicial y rutas heredadas de actualización. `HistorialEstadoPedido` conserva estado anterior/nuevo y responsable. Las filas de auditoría son append-only mediante el contexto de la aplicación. Productos activos con `Stock <= StockMinimo` generan alertas, incluidos los agotados. Conflictos de stock/concurrencia devuelven **409**; transiciones inválidas, **422**.

### Experiencia Web y Mobile

Parsing centralizado de `ProblemDetails`, mensajes por campo, recuperación de sesión 401, avisos 403, estados vacíos/carga/reintento y bloqueo de doble envío. Pedidos tienen filtros por cliente/fecha/estado, badges semánticos y confirmación de acciones destructivas. Inventario muestra movimientos y ajustes con motivo obligatorio.

Web inicia en tema claro y permite tema oscuro persistido en `localStorage` (`cp-theme`). Tokens semánticos, foco visible, números tabulares, checkout lateral sticky, copilot editable, stepper, timeline, pagos y reportes comparten identidad. El rol mostrado en la cabecera es informativo: la API autoriza. Expo comparte la paleta clara, controles táctiles, resumen fijo y actualización por gesto; no incorpora tema oscuro nativo en esta iteración. Ver [validación visual](docs/UI-POLISH.md).

## Borradores IA, idempotencia y webhooks n8n

### Revisar antes de confirmar

`POST /api/pedidos/borrador-ia` requiere sesión y la misma política de acceso al cliente que crear pedidos. Valida propiedad antes de interpretar; admite hasta 400 caracteres, 100 líneas y 400 productos activos. La IA **no escribe en la base ni modifica stock**: devuelve un borrador para revisión, que usa el checkout transaccional existente.

```http
POST /api/pedidos/borrador-ia
Authorization: Bearer <access-token>
Content-Type: application/json

{"texto":"Necesito 3 remeras negras talle L y 5 buzos grises M","clienteId":1}
```

`OrderDraftDto` incluye `itemsResueltos`, `itemsConAdvertencia`, `itemsNoReconocidos`, `totalEstimado` y `parserUtilizado` (`llm` o `fallback`). Precios, subtotales y stock se verifican contra productos activos reales; IDs inventados/inactivos se rechazan y las ambigüedades requieren selección. Las tallas/colores son etiquetas extraídas de nombres/descripciones, no nuevas tablas de variantes.

- Sin clave: `DeterministicOrderDraftParser` normaliza español, plurales, cantidades, talles/colores y utiliza coincidencia conservadora de una edición. No es un modelo general de lenguaje.
- OpenAI opcional: Responses API, JSON Schema estricto y `store:false`, sin herramientas ni acceso a base. Solo catálogo mínimo y texto del usuario se envían al proveedor.
- Rechazos, respuestas incompletas/inválidas, timeouts y errores HTTP activan la alternativa local con advertencia visible. La cancelación del solicitante se respeta.
- No pegar datos personales, de pago ni sensibles. Las claves permanecen del lado servidor y las redirecciones HTTP del proveedor están deshabilitadas.

| Variable de entorno | Uso / valor predeterminado |
| --- | --- |
| `AiAssistant__Provider` | `OpenAI`; `Fallback` fuerza interpretación local |
| `AiAssistant__ApiKey` | Vacía: modo local; nunca colocar en Vite/Expo |
| `AiAssistant__Model` | `gpt-4.1-mini`; requiere Structured Outputs estricto |
| `AiAssistant__BaseUrl` | `https://api.openai.com/v1/`, HTTPS sin credenciales/query/fragment |
| `AiAssistant__TimeoutSeconds` | 20, configurable de 1 a 60 |

Con User Secrets, desde el proyecto API: `dotnet user-secrets set "AiAssistant:ApiKey" "<server-side-api-key>"`. Configurar proveedor/modelo/base del mismo modo. No publicar valores reales.

### Creación idempotente

```http
POST /api/pedidos
Authorization: Bearer <access-token>
Idempotency-Key: 39ee42d3-9058-4d4a-bdf6-a582b1c383e4
Content-Type: application/json

{"clienteId":1,"detalles":[{"productoId":1,"cantidad":3}]}
```

Se conserva **201 Created**, ID numérico y `Location`. La clave opcional acepta 1–128 caracteres ASCII alfanuméricos o `._:-`; el índice único binario `(UsuarioId, IdempotencyKey)` y hash SHA-256 normalizan orden de líneas y productos duplicados. Mismo contenido devuelve el pedido original sin reservar otra vez; contenido diferente con la misma clave devuelve **409**. Una transacción fallida no consume la clave. El alcance es el usuario autenticado.

Web/Expo generan claves aleatorias criptográficas: las reutilizan en reintentos sin cambios y las rotan al editar o completar. El intento vive en memoria; recargar/cerrar inicia otro. Ante resultado incierto, consultar el historial antes de empezar nuevamente. Sin cabecera se conserva el comportamiento anterior. No hay vencimiento automático de registros.

### Outbox y n8n

`AiDraftIdempotencyAndOutbox` agrega `IdempotencyRecords` y `OutboxEvents`. `PedidoConfirmado` se registra al entrar exitosamente en `Confirmado`. `StockBajoDetectado` se registra al cruzar hacia `Stock <= StockMinimo`, incluso por umbral/activación o alta ya baja; no se repite con cada cambio mientras sigue bajo.

Los eventos se confirman en la transacción de negocio; el despachador envía fuera de ella. Un receptor caído no revierte el pedido. El cuerpo incluye `eventId`, `eventType`, `fechaUtc` y `data`. Cabeceras: `X-Webhook-Id`, `X-Webhook-Event`, `X-Webhook-Attempt` y firma opcional `X-Webhook-Signature: sha256=<hex>` sobre los bytes UTF-8 exactos mediante HMAC-SHA256.

| Variable | Predeterminado |
| --- | --- |
| `Webhooks__Enabled` | `false`; los eventos igualmente se guardan |
| `Webhooks__Url` | Vacía; endpoint fijo HTTPS confiable |
| `Webhooks__SigningKey` | Vacía: sin firma; configurar secreto compartido en servidor |
| `Webhooks__AllowLocalHttp` | `false`; solo loopback con opt-in en Development |
| `Webhooks__TimeoutSeconds` | 10 por intento |
| `Webhooks__MaxAttempts` | 8 |
| `Webhooks__PollSeconds` / `BatchSize` | 5 segundos / 10 eventos |

n8n debe conservar el cuerpo crudo, validar HMAC en tiempo constante, deduplicar `eventId` de forma durable y confirmar 2xx tras aceptar duraderamente. La entrega es **al menos una vez**, no exactamente una vez. Leases atómicos con vencimiento coordinan workers; reintentos con backoff van de 5 segundos a 5 minutos. Supervisar `Pendiente`, `EnProceso`, `Enviado`, `Agotado`. No hay UI/API de reencolado administrativo en esta etapa. Nunca entregar credenciales de creación al modelo.

## Reportes y exportaciones

Solo `Admin`/`Operador`; `Cliente` recibe 403 y credenciales inválidas, 401:

| Función | Endpoint |
| --- | --- |
| KPIs y rotación | `GET /api/reportes/resumen` |
| Líneas de pedidos | `GET /api/reportes/pedidos/exportar?formato=csv` o `xlsx` |
| Movimientos auditados | `GET /api/reportes/movimientos-stock/exportar?formato=csv` o `xlsx` |

Filtros: `desde`, `hasta` (`YYYY-MM-DD`), `estado`, `productoId`. Días UTC inclusivos; por defecto últimos 30 días y máximo 366. Fechas inválidas/invertidas, estado desconocido, ID no positivo o formato distinto de `csv`/`xlsx` devuelven **400 ProblemDetails**. El tablero permite Hoy, 7 días, 30 días o personalizado; las descargas usan los filtros aplicados y bloquean envíos simultáneos.

- `totalFacturado`: importes históricos de líneas en pedidos actualmente **Confirmado o Entregado**. Es un KPI operativo, no facturación fiscal ni ganancia.
- `ticketPromedio`: ese importe dividido por pedidos elegibles distintos, con dos decimales.
- `cantidadPedidos`/`pedidosPorEstado`: pedidos distintos de todos los estados seleccionados; los importes por estado no equivalen todos a ventas.
- `tasaCancelacion`: cancelados/total por 100, cero si no hay pedidos.
- `topProductos`: cinco productos por unidades elegibles, desempate por ID, precio histórico, stock promedio y rotación.
- Rotación: unidades vendidas / media de stock disponible al inicio y final, reconstruido del historial; no es rotación contable por costo ni promedio ponderado temporal. Sin historial o con media cero devuelve null.
- `itemsStockBajo`: productos activos actualmente en/bajo umbral; independiente de filtros históricos de fecha/estado.

Las fechas de ventas filtran creación del pedido y el estado es el actual, no el histórico al cierre. El producto filtra líneas y los conteos siguen siendo pedidos distintos. Nombres actuales del catálogo, precios históricos del pedido.

CSV: comas, campos escapados, CRLF, UTF-8 con BOM y protección contra fórmulas en texto no confiable. XLSX: libro ZIP/SpreadsheetML real, números tipados, texto sin fórmulas, encabezados congelados y autofiltro; no lleva BOM. Ambos conservan encabezados en español, UTC `Z`, descarga adjunta y `Cache-Control:no-store`. Movimientos incluyen responsable, motivo y stock anterior/nuevo. Con filtro de estado se excluyen movimientos sin pedido. Máximo **50 000 filas**; superar devuelve 400 para acotar, sin truncamiento silencioso. Generación en memoria, no jobs masivos.

## Mercado Pago y comprobantes PDF

| Función | Endpoint |
| --- | --- |
| Preferencia Checkout Pro | `POST /api/pedidos/{id}/preferencia-pago` |
| Estado del pago | `GET /api/pedidos/{id}/pago` |
| PDF autenticado | `GET /api/pedidos/{id}/comprobante` |
| Acreditación simulada | `POST /api/pedidos/{id}/simular-pago` |
| Notificación firmada | `POST /api/webhooks/mercadopago?data.id=<payment-id>` |

Las primeras cuatro requieren personal autorizado o cliente propietario; simular solo existe en modo simulado. El callback es anónimo a nivel transporte, pero exige verificación HMAC.

El retorno del navegador **nunca confirma el pedido**. El servidor valida `x-signature`, `x-request-id` y el `data.id` de query, verifica HMAC-SHA256 en tiempo constante y consulta el pago al proveedor (reverse-fetch). Comprueba ID, cuenta cobradora, entorno, ARS, importe exacto, referencia y correlación de metadata. Ignora estados enviados por cliente/cuerpo. Firma inválida: 401 auditado sin consultar proveedor; falla del proveedor: 502 sanitizado y reintentable; conflicto de vinculación/importe: 409.

La preferencia usa líneas/precios reales, exige `Pendiente` y respeta la reserva auditada existente; no vuelve a descontar stock. Un agregado por pedido y leases evitan llamadas paralelas normales; una caída entre el proveedor y la persistencia puede exigir conciliación.

`PagosMercadoPagoYWebhooks` agrega `PagosPedidos` y `WebhookPagoLogs`. Pago acreditado, notificación única, confirmación, historial y evento outbox se confirman atómicamente. Redelivery idéntica devuelve 200 sin duplicar cambios. La fecha firmada se valida por formato; no hay descarte estricto por antigüedad: la seguridad de repetición depende de reverse-fetch e idempotencia durable.

Aprobaciones tardías no reviven pedidos cancelados. Reintegros/contracargos o cancelación de un pedido pagado se marcan para revisión; no se afirma un reintegro automático. Otra acreditación no reemplaza la referencia ya acreditada. Reintegros automáticos, contabilidad parcial y UI de conciliación quedan fuera.

Con acceso externo deshabilitado (predeterminado), o sin `MercadoPago__AccessToken`, se selecciona simulación: no cobra dinero real y utiliza el mismo procesador HMAC/reverse-fetch/transaccional con fixtures locales. No es liquidación real ni modo distribuido; su proveedor simulado vive en memoria. Con `MercadoPago__EnableExternalProvider=true` y token, el modo real exige secretos/URLs válidos al iniciar y deshabilita simulación.

| Configuración servidor | Uso |
| --- | --- |
| `MercadoPago__AccessToken` | Credencial; vacía activa simulación |
| `MercadoPago__WebhookSecret` | Secreto de notificaciones, separado del token |
| `MercadoPago__CollectorId` | Cuenta cobradora requerida en modo real |
| `MercadoPago__NotificationUrl` | URL pública HTTPS terminada en `/api/webhooks/mercadopago` |
| `MercadoPago__SuccessUrl`, `FailureUrl`, `PendingUrl` | Retornos HTTPS confiables, sin autoridad para confirmar |
| `MercadoPago__UseSandbox` | `false`; activar para pruebas del proveedor |
| `MercadoPago__TimeoutSeconds` | 15, rango 1–30 |
| `Comprobante__RazonSocial`, `Cuit`, `PuntoVenta` | Emisor; CUIT opcional; serie `0001` predeterminada |

Configurar mediante User Secrets o secretos del hosting, nunca variables públicas Vite/Expo. El webhook real necesita API HTTPS pública, no solo un retorno al localhost.

PDFsharp Core 6.2.3 (MIT) y Noto Sans embebida generan PDF multiplataforma con emisor, cliente, UTC, líneas, importes ARS, estados y referencia del pago o pendiente. Pedidos largos paginan. Número estable con la misma configuración: serie e identidad del pedido; puede tener saltos. Refleja el estado actual, no una emisión fiscal inmutable. **No es factura autorizada por ARCA ni comprobante emitido por Mercado Pago.** Expo valida/guarda/comparte el PDF con sus adaptadores; tokens nunca van en URLs. El uso nativo requiere build/share sheet compatibles.

## Arquitectura y operación

[Decisiones de arquitectura y carreras SQL reproducibles](docs/adr/README.md). La API usa tokens GUID de concurrencia, no columnas SQL rowversion. El showcase estático no se conecta a API/SQL ni a proveedores pagos.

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

`ComercioPedidos/backend/` contiene `Application` (entidades, reglas, DTOs y contratos), `Infrastructure` (EF/SQL y servicios), `API` (composición, seguridad y endpoints) y pruebas. No se inventa un proyecto Domain separado. Web está en `ComercioPedidos/frontend/`; Mobile, en `comercio-pedidos-mobile/`.

### Stack completo con Docker Compose

Requiere Docker Engine/Compose v2, host x86-64 compatible y al menos 2 GB para SQL Server, además del resto del stack.

```powershell
Copy-Item .env.example .env
# Configurar claves independientes MSSQL_SA_PASSWORD y SQL_APP_PASSWORD:
# 20–128 caracteres con mayúsculas, minúsculas, dígitos y símbolos.
# Configurar OIDC_AUTHORITY HTTPS y OIDC_AUDIENCE propios.
docker compose config --quiet
docker compose up --build -d
docker compose ps -a
```

Abrir `http://localhost:8080`. Solo Nginx publica puerto; sirve SPA y proxy `/api/`/`/health/`. Cadena: SQL sano → inicialización exitosa → API lista → Nginx. `initialize` termina con código 0; falla de migración bloquea el arranque. Inicializador migra con credencial administrativa y prepara `comercio_app` con lectura/escritura; la API no recibe permisos de administración/esquema. Ejecutar un solo inicializador antes de escalar.

`SEED_DEMO_DATA=false` por defecto; activarlo solo si se desea sembrar una base comercial vacía, con tres productos, un cliente ficticio y sus auditorías/eventos. Repetir no duplica ni reemplaza datos existentes. Sin claves IA/pagos: fallback y simulación; webhooks deshabilitados. SQL Developer es para desarrollo/pruebas, no licencia de producción. Configurar TLS, certificados y edición SQL apropiada en producción; el ejemplo local confía en certificado SQL interno y desactiva redirección HTTPS para el salto HTTP interno.

`.env` está ignorado y fuera de los contextos Docker, pero administradores Docker pueden inspeccionar variables. No publicar salida expandida de configuración. Solo el proxy configurado es confiable; cambiar subnet/IP juntos si hay conflicto.

```sh
docker compose logs -f api
docker compose run --rm initialize
docker compose up --build -d
docker compose down
```

`sql-data` persiste datos. Cambiar `.env` no rota por sí solo la clave `sa`: coordinar con SQL Server. **`docker compose down -v` borra datos** y solo corresponde a limpieza aislada. Ver la [auditoría de hosting y despliegue](README.md#deployment-audit-and-hosting-configuration); no se debe asumir que la demo externa despliega automáticamente este backend.

### Salud, correlación y límites

- `GET /health/live`: 200 sin SQL.
- `GET /health/ready`: 200 con conexión a base, 503 si falla; sin detalles sensibles.
- Nginx `/healthz`: disponibilidad del servidor estático.
- `X-Correlation-ID`: devuelve un valor ASCII seguro de 1–64 letras/dígitos/`._-` o genera uno nuevo. `ProblemDetails` incorpora `correlationId` y conserva `traceId`/`mensaje`.
- Logs estructurados sin query, cuerpos, tokens ni credenciales. CORS expone correlación, `Retry-After` y `Content-Disposition`.

Cuotas por ventana fija, sin cola y **por instancia**: IA 10 por sujeto, perímetro anónimo/auth 30 por IP, callbacks 120/IP y simulación 20/sujeto por minuto. `RateLimiting__AiDraftPermitLimit`, `AuthenticationPermitLimit` y `WindowSeconds` permiten configurar las primeras cuotas/ventana. Rechazo: **429 `application/problem+json`** con `Retry-After`. Salud queda exenta. No se incorpora un login; los límites en memoria no reemplazan un gateway distribuido ni permiten confiar en cualquier `X-Forwarded-For`.

## Instalación local

.NET SDK 10, Node 22+, SQL Server o LocalDB en Windows, EF CLI fijada en `.config/dotnet-tools.json`. Dispositivos requieren Expo SDK 57 compatible; iOS simulator, macOS.

Desde el repositorio en `main`:

```powershell
$api = 'ComercioPedidos/backend/ComercioPedidos.API'
dotnet restore ComercioPedidos/backend/ComercioPedidos.slnx --force
dotnet tool restore
$env:ConnectionStrings__ComercioPedidos = 'Server=(localdb)\MSSQLLocalDB;Database=ComercioPedidosLocal;Integrated Security=true;TrustServerCertificate=true'
dotnet user-secrets set 'ConnectionStrings:ComercioPedidos' "$env:ConnectionStrings__ComercioPedidos" --project $api
dotnet ef database update --project ComercioPedidos/backend/ComercioPedidos.Infrastructure --startup-project $api
dotnet user-secrets set 'Authentication:Audience' 'comerciopedidos-local' --project $api
dotnet user-secrets set 'Authentication:Issuer' 'dotnet-user-jwts' --project $api
dotnet user-jwts create --project $api --name local-operator --role Admin --audience comerciopedidos-local --issuer dotnet-user-jwts --valid-for 2h
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project $api --no-launch-profile --urls http://localhost:5272
```

La factoría EF lee la conexión del entorno; mantenerla al migrar. Esto crea esquema sin datos comerciales; crear por UI/API o usar seed controlado en base aislada. Pegar el token temporal en **Acceso de desarrollo**. `user-jwts` genera material fuera del repo y modifica configuración Development; no subir esos cambios, tokens ni claves. `sub` ya se genera desde `--name`; no duplicarlo. Para un cliente: rol `Cliente` y claim `cliente_id` válido. El control manual guarda token solo en memoria y es de desarrollo.

API: `http://localhost:5272/api`; Swagger Development: `http://localhost:5272/swagger`.

Otra terminal para Web:

```powershell
Set-Location ComercioPedidos/frontend
npm ci --ignore-scripts
$env:VITE_API_URL = 'http://localhost:5272/api'
npm run dev -- --host localhost --port 5173 --strictPort
```

Abrir `http://localhost:5173`; otros orígenes necesitan `Cors:AllowedOrigins`. Otra terminal para Mobile:

```powershell
Set-Location comercio-pedidos-mobile
npm ci --ignore-scripts
$env:EXPO_PUBLIC_API_URL = 'http://localhost:5272/api'
npm run web
# O bien: npm start
```

En dispositivo reemplazar localhost por IP LAN alcanzable y enlazar API a esa interfaz. Android emulator suele utilizar `10.0.2.2`. Revisar CORS de navegadores y políticas HTTP/HTTPS de la plataforma; instalar dependencias nativas compatibles mediante `npx expo install`.

Producción configura `ConnectionStrings__ComercioPedidos`, `Authentication__Authority` HTTPS, `Audience`, `Issuer` si corresponde y `Cors__AllowedOrigins__0`. Los valores de roles son exactamente `Admin`, `Operador`, `Cliente`. Integrar el SDK OIDC elegido mediante `setAccessTokenProvider` en Web `src/services/http.ts` o Mobile `src/services/authorizedFetch.ts`. La API valida tokens; no implementa proveedor de identidad, login alojado ni renovación de sesiones.

## Pruebas y builds

```powershell
dotnet build ComercioPedidos/backend/ComercioPedidos.slnx --no-incremental -warnaserror
# Windows: ejecutar también los casos SQL reales con bases temporales aisladas.
$env:COMERCIO_TEST_SQL_SERVER = '(localdb)\MSSQLLocalDB'
dotnet test ComercioPedidos/backend/ComercioPedidos.slnx --no-build
Remove-Item Env:COMERCIO_TEST_SQL_SERVER
```

**212 casos .NET: 57 unitarios y 155 de integración aprobados sobre SQL Server/LocalDB real** (209 existentes + 3 carreras sincronizadas de cinco peticiones). La ejecución SQLite omite explícitamente los ocho facts exclusivos de SQL Server; no demuestra concurrencia de SQL Server. Ver [ADRs y reproducción](docs/adr/README.md).

En cada cliente: `npm run typecheck`, `npm run lint`, `npm run build`. En Web, `npm test` ejecuta **25 pruebas compartidas** del núcleo de ambos clientes. Expo exporta Android/iOS/Web, no APK/IPA firmadas ni certificación de dispositivo.

Playwright: iniciar Web en 4175 y Expo Web en 8087; desde Web ejecutar `npm run test:ux`. Usa fixtures HTTP controlados y Chrome, no modifica un despliegue real. Las capturas oficiales actuales proceden del showcase de navegador; la API/SQL se verifica por separado. CI valida backend SQLite/LocalDB, clientes y smoke Docker. Ver [UX](UX-ETAPA2.md), [rediseño](docs/UI-POLISH.md) y [auditorías](docs/ui-accessibility.json).

## Galería

1440×1080, escala 1, datos ficticios del showcase explícito del navegador. Las capturas no ejecutan SQL ni verifican pagos reales. [Procedencia y reproducción](docs/screenshots/README.md).

### Catálogo y checkout

Cantidades según disponibilidad y total revisable; la creación reserva stock de sesión de forma atómica.

![Catálogo y checkout](docs/screenshots/01-catalog-and-order-flow.png)

### Gestión de pedidos

Filtros por cliente, fecha y estado con badges semánticos discretos.

![Gestión de pedidos](docs/screenshots/02-orders-management-filters.png)

### Historial del pedido

Transiciones y operador ficticio responsable, reflejando el flujo transaccional de la API.

![Historial del pedido](docs/screenshots/03-order-status-timeline.png)

### Movimientos de inventario

Alertas de reposición, ajustes con motivo e historial de cantidades anteriores/nuevas.

![Movimientos de inventario](docs/screenshots/04-inventory-stock-movements.png)

### Disponibilidad

Productos disponibles, con stock bajo y sin stock.

![Disponibilidad](docs/screenshots/05-catalog-stock-availability.png)

### Borradores Preview

Parser determinístico local, filtro de alcance de 400 caracteres y advertencias antes del checkout, sin llamadas externas ni escrituras directas.

![Borradores Preview](docs/screenshots/05-ai-order-drafting.png)

### Reportes operativos

KPIs de sesión dinámicos, comparativas por producto y descargas CSV/XLSX reales; criterios de cálculo desplegables.

![Reportes operativos](docs/screenshots/06-operational-reports.png)

### Checkout simulado

Pago pendiente con controles de simulación. HMAC/reverse-fetch del servidor se prueban por separado.

![Checkout simulado](docs/screenshots/07-payments-and-receipts.png)

### Simulación aprobada y PDF

La aprobación actualiza el pedido y habilita un PDF no fiscal generado en el cliente, sin cobros reales.

![Simulación aprobada y PDF](docs/screenshots/10-approved-payment-and-receipt.png)

### Reportes en modo oscuro

La misma interfaz neutra de reportes con alto contraste en modo oscuro.

![Reportes en modo oscuro](docs/screenshots/08-dark-operational-reports.png)

### Asistente Preview oscuro

El aviso Preview y las advertencias de stock mantienen legibilidad en modo oscuro.

![Asistente Preview oscuro](docs/screenshots/09-dark-ai-copilot.png)

## FinOps / Costos

[Default-safe external services, offline operation and hosting limits / Proveedores externos, ejecución offline y límites de hosting](FINOPS.md).

Explicit billing opt-in / Habilitación explícita de consumo: `AiAssistant__EnableExternalProvider=true` (LLM), `MercadoPago__EnableExternalProvider=true` (payments/pagos). Defaults: false; never enable in CI.

## UI operativa y showcase estático interactivo

La [demo pública](https://nicolas-giron-comerciopedidos-demo.nicogiron09.chatgpt.site/) usa las mismas pantallas React con un adaptador Axios explícito y datos en memoria. No contacta API, OpenAI, Mercado Pago, OIDC ni receptores webhook. Recargar reinicia los datos ficticios. El build conectado conserva autenticación y nunca convierte un error de API en datos de demostración.

Permite crear/cancelar pedidos con stock de sesión, revisar borradores Preview con filtro de alcance y límite de 400 caracteres, calcular KPIs dinámicos, descargar CSV/XLSX, simular aprobación Checkout Pro y descargar PDF no fiscal. Son simulaciones del navegador; no implican que el hosting estático ejecute transacciones SQL ni verifique pagos reales. Se conservan los 209 tests backend y los opt-in de FINOPS.md.

La galería se regeneró a **1440×1080, escala 1** con este escenario local: bordes de 1px, radios de 6px, cifras tabulares y superficies neutras claro/oscuro. Ver [ejecución y despliegue](docs/SHOWCASE.md) y [procedencia de capturas](docs/screenshots/README.md).

El workflow `showcase.yml` valida PRs y publica GitHub Pages únicamente desde main tras el merge. Pages está configurado con GitHub Actions. La URL existente de Sites se publica por separado desde la fuente probada; un push a GitHub no actualiza automáticamente ese hosting. Ambas salidas son estáticas, sin proveedores pagos.
