# Kanban

Tablero Kanban colaborativo en tiempo real: frontend en React y microservicios en ASP.NET Core, con Docker, RabbitMQ y testing. Todo el stack es gratuito y se ejecuta en local.

## Estado

- **Semana 1:** `Boards.Api` con EF Core y PostgreSQL, API REST de tableros, columnas y tarjetas, bloqueo optimista (409 al mover con una versión antigua), tests unitarios del dominio y tests de integración con Testcontainers.
- **Semana 2:** frontend en React con la lista de tableros y el tablero con drag & drop (dnd-kit), actualizaciones optimistas que se deshacen si la API responde con error o conflicto, y tests de componentes con Vitest.

- **Semana 3:** `Boards.Api` publica cada cambio en RabbitMQ con un Outbox transaccional; `Activity.Api` guarda el historial de cada tablero y `Realtime.Hub` lo reenvía por SignalR, de modo que el tablero y el panel de actividad se actualizan solos en todas las pestañas que lo tienen abierto. Tests de mensajería con RabbitMQ en Testcontainers.

Próximas semanas: Identity, Gateway y Notifications (4), Playwright y demo (5).

## Arrancar

```bash
docker compose up --build
```

| Qué | URL |
| --- | --- |
| Web | http://localhost:5173 |
| Boards.Api (referencia de la API con Scalar) | http://localhost:5001/scalar/v1 |
| OpenAPI | http://localhost:5001/openapi/v1.json |
| Health check (incluye PostgreSQL) | http://localhost:5001/health |
| Activity.Api | http://localhost:5002/api/activity/boards/{boardId} |
| Realtime.Hub (SignalR) | http://localhost:5003/hubs/boards |
| RabbitMQ UI | http://localhost:15672 (`guest` / `guest`) |
| Mailpit | http://localhost:8025 |

Las migraciones se aplican solas al arrancar (`Database:MigrateOnStartup`, activo en Development y en el compose). Cada servicio con datos tiene su propia base de datos en el mismo PostgreSQL: `boards` y `activity`.

## Frontend

SPA en React 19 + TypeScript con Vite, TanStack Query, React Router, dnd-kit, SignalR y Tailwind CSS. Habla solo con su propio origen y un proxy reparte las rutas, así que no hace falta CORS:

| Ruta | Servicio | Desarrollo (Vite) | Docker (Nginx) |
| --- | --- | --- | --- |
| `/api/activity` | Activity.Api | `http://localhost:5002` (`ACTIVITY_URL`) | `activity-api` |
| `/api` | Boards.Api | `http://localhost:5001` (`API_URL`) | `boards-api` |
| `/hubs` | Realtime.Hub, con WebSocket | `http://localhost:5003` (`HUB_URL`) | `realtime-hub` |


- **Tableros:** lista de tableros y formulario para crear uno.
- **Tablero:** columnas y tarjetas, formularios para añadir columnas y tarjetas, y arrastrar tarjetas dentro de una columna o entre columnas, con ratón, táctil o teclado (espacio o Enter para coger la tarjeta, flechas para moverla entre columnas y dentro de una columna, espacio o Enter para soltarla, Escape para cancelar).
- **Movimiento optimista:** la tarjeta se mueve al soltarla y se envía la versión que tenía. Si la API responde 409, vuelve a su sitio, el tablero se recarga y aparece un aviso.
- **Tiempo real:** al abrir un tablero la web se une a su grupo en Realtime.Hub. Con cada evento recarga el tablero y la actividad (salvo mientras un movimiento propio está en curso, para no deshacerlo a medias), y al reconectar se vuelve a unir y recarga lo que se haya perdido.
- **Panel de actividad:** lo último que ha pasado en el tablero ("“Login” moved from To do to Done"), con tiempos relativos y el estado de la conexión (Live, Connecting…, Offline).

Diseño: tarjetas como fichas de archivo (línea roja bajo el título, renglones azules en la descripción) sobre un fondo gris azulado, con Archivo como única tipografía, condensada en los títulos.

## API de Boards

Todas las rutas cuelgan de `/api/boards`. Los errores se devuelven como Problem Details (RFC 7807). Aún no hay autenticación: llega en la Semana 4.

| Método | Ruta | Qué hace |
| --- | --- | --- |
| `GET` | `/api/boards` | Lista los tableros |
| `POST` | `/api/boards` | Crea un tablero `{ "name" }` |
| `GET` | `/api/boards/{boardId}` | Tablero con columnas y tarjetas ordenadas |
| `PUT` | `/api/boards/{boardId}` | Renombra el tablero `{ "name" }` |
| `DELETE` | `/api/boards/{boardId}` | Borra el tablero con todo su contenido |
| `POST` | `/api/boards/{boardId}/columns` | Añade una columna al final `{ "title" }` |
| `PUT` | `/api/boards/{boardId}/columns/{columnId}` | Renombra una columna `{ "title" }` |
| `POST` | `/api/boards/{boardId}/columns/{columnId}/move` | Mueve una columna `{ "position" }` |
| `DELETE` | `/api/boards/{boardId}/columns/{columnId}` | Borra una columna y sus tarjetas |
| `POST` | `/api/boards/{boardId}/columns/{columnId}/cards` | Añade una tarjeta al final `{ "title", "description" }` |
| `GET` | `/api/boards/{boardId}/cards/{cardId}` | Obtiene una tarjeta |
| `PUT` | `/api/boards/{boardId}/cards/{cardId}` | Edita una tarjeta `{ "title", "description", "version" }` |
| `POST` | `/api/boards/{boardId}/cards/{cardId}/move` | Mueve una tarjeta `{ "columnId", "position", "version" }` |
| `DELETE` | `/api/boards/{boardId}/cards/{cardId}` | Borra una tarjeta |

Códigos de error: `400` (título vacío o demasiado largo, posición fuera de rango, JSON incompleto), `404` (tablero, columna o tarjeta inexistente) y `409` (versión de la tarjeta antigua; la respuesta incluye `currentVersion`).

### Probarlo con curl

```bash
B=http://localhost:5001/api/boards
BOARD=$(curl -s -X POST $B -H 'Content-Type: application/json' -d '{"name":"Sprint 1"}' | jq -r .id)
TODO=$(curl -s -X POST $B/$BOARD/columns -H 'Content-Type: application/json' -d '{"title":"To do"}' | jq -r .id)
DONE=$(curl -s -X POST $B/$BOARD/columns -H 'Content-Type: application/json' -d '{"title":"Done"}' | jq -r .id)
CARD=$(curl -s -X POST $B/$BOARD/columns/$TODO/cards -H 'Content-Type: application/json' -d '{"title":"Login"}' | jq -r .id)

# Mover a "Done" con la versión 1 → 200 y la tarjeta pasa a la versión 2
curl -i -X POST $B/$BOARD/cards/$CARD/move -H 'Content-Type: application/json' -d "{\"columnId\":\"$DONE\",\"position\":0,\"version\":1}"

# Repetir con la versión 1, ya antigua → 409 Conflict
curl -i -X POST $B/$BOARD/cards/$CARD/move -H 'Content-Type: application/json' -d "{\"columnId\":\"$TODO\",\"position\":0,\"version\":1}"
```

También hay un archivo [`Boards.Api.http`](src/Boards.Api/Boards.Api.http) con una petición por endpoint.

### Diseño

- `Boards.Api` es un solo proyecto con capas por carpeta y namespace: `Domain` (agregado `Board` con `Column` y `Card`, sin dependencias de EF ni de ASP.NET Core), `Application` (casos de uso y DTOs), `Infrastructure` (EF Core, migraciones), `Endpoints` y `Middleware`. La regla "el dominio no depende de la infraestructura" se comprobará con NetArchTest en la Semana 4.
- Las posiciones de columnas y tarjetas empiezan en 0 y son consecutivas: al mover o borrar, el dominio renumera la columna de origen y la de destino.
- Bloqueo optimista: cada tarjeta tiene una `Version` que sube al editarla o moverla (no cuando se renumera porque se mueve otra). El cliente envía la versión que conoce; si no coincide, el dominio responde 409. Además, `Version` es token de concurrencia de EF Core, así que dos peticiones simultáneas con la misma versión también acaban en un 200 y un 409.

## Mensajería (Semana 3)

```
Boards.Api ──(misma transacción)──▶ outbox_messages ──▶ OutboxDispatcher ──▶ exchange boards.events (topic)
                                                                                 │ board.#
                                                        ┌────────────────────────┴────────────────────┐
                                                        ▼                                             ▼
                                                 cola activity                                 cola realtime
                                                        ▼                                             ▼
                                         Activity.Api (historial)                     Realtime.Hub ──SignalR──▶ navegadores
```

- **Contratos:** `src/BuildingBlocks` tiene los eventos (`CardMoved`, `ColumnCreated`, `BoardDeleted`…), el cliente de RabbitMQ (RabbitMQ.Client, sin MassTransit) y el Outbox. Las routing keys siguen el patrón `board.card.moved`, `board.column.created`, `board.deleted`.
- **Outbox transaccional:** `Boards.Api` no publica directamente. Guarda el evento en `outbox_messages` en la misma transacción que el cambio, así que no hay cambios sin evento ni eventos de cambios que no llegaron a guardarse. Un proceso en segundo plano lee los pendientes (`FOR UPDATE SKIP LOCKED`, para poder tener varias instancias), los publica con confirmación del broker y los marca como publicados. Si RabbitMQ está caído, los eventos esperan en la tabla.
- **Consumidores:** cada uno tiene su cola durable con ACK manual y procesa cada mensaje en su propio scope de DI.
  - **Reintentos con espera:** si el handler falla, el mensaje se reenvía a `{cola}.retry.N`, que tiene un TTL y lo devuelve a la cola principal al expirar (1 s, 5 s y 30 s en `activity`).
  - **Dead Letter Queue:** agotados los reintentos, o si el mensaje no se puede leer, va a `{cola}.dlq` para revisarlo en la UI de RabbitMQ.
- **Idempotencia:** RabbitMQ entrega "al menos una vez". `Activity.Api` guarda el id de cada mensaje procesado en `processed_messages`, en la misma transacción que la entrada del historial, y descarta los duplicados.
- **Tiempo real:** `Realtime.Hub` no guarda nada; reenvía cada evento al grupo SignalR del tablero (`board:{id}`) como `boardEvent`.

## Desarrollo

```bash
docker compose up -d postgres rabbitmq   # dependencias para dotnet run
dotnet run --project src/Boards.Api      # http://localhost:5001
dotnet run --project src/Activity.Api    # http://localhost:5002
dotnet run --project src/Realtime.Hub    # http://localhost:5003
dotnet test                      # unitarios + integración (necesita Docker para Testcontainers)
cd web && npm install && npm run dev   # http://localhost:5174, con la API en marcha
cd web && npm test                     # tests de componentes
```

Para crear una migración: `dotnet tool restore` y después `dotnet ef migrations add <Nombre> -p src/Boards.Api -o Infrastructure/Migrations` (o `-p src/Activity.Api`).

| Proyecto de tests | Qué prueba |
| --- | --- |
| `tests/Boards.UnitTests` | Reglas del dominio con xUnit + Shouldly: posiciones, movimientos, validaciones y versiones |
| `tests/Boards.IntegrationTests` | Endpoints con `WebApplicationFactory` contra PostgreSQL y RabbitMQ en Testcontainers: CRUD, 400, 404, 409 y que cada cambio se publica (y un 409 no publica nada) |
| `tests/Activity.IntegrationTests` | `CardMoved` llega al historial, un duplicado se guarda una sola vez, un mensaje ilegible va a la DLQ, un fallo se reintenta con espera y uno persistente acaba en la DLQ |
| `tests/Realtime.IntegrationTests` | Un evento publicado en RabbitMQ llega por SignalR solo a los clientes de ese tablero |
| `web/src/**/*.test.ts(x)` | Vitest + Testing Library + MSW: lista de tableros, tablero, formularios, cálculo de movimientos, deshacer el movimiento optimista ante un 409, panel de actividad y conexión en tiempo real (con un `HubConnection` falso) |

También se puede abrir en GitHub Codespaces o en un Dev Container (`.devcontainer/`).
