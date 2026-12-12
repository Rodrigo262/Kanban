# Kanban

Tablero Kanban colaborativo en tiempo real: frontend en React y microservicios en ASP.NET Core, con Docker, RabbitMQ y testing. Todo el stack es gratuito y se ejecuta en local.

## Estado

- **Semana 1:** `Boards.Api` con EF Core y PostgreSQL, API REST de tableros, columnas y tarjetas, bloqueo optimista (409 al mover con una versión antigua), tests unitarios del dominio y tests de integración con Testcontainers.
- **Semana 2:** frontend en React con la lista de tableros y el tablero con drag & drop (dnd-kit), actualizaciones optimistas que se deshacen si la API responde con error o conflicto, y tests de componentes con Vitest.

Próximas semanas: RabbitMQ con Outbox, Activity.Api y Realtime.Hub (3), Identity, Gateway y Notifications (4), Playwright y demo (5).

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
| RabbitMQ UI | http://localhost:15672 (`guest` / `guest`) |
| Mailpit | http://localhost:8025 |

Las migraciones se aplican solas al arrancar (`Database:MigrateOnStartup`, activo en Development y en el compose).

## Frontend

SPA en React 19 + TypeScript con Vite, TanStack Query, React Router, dnd-kit y Tailwind CSS. Llama a la API en su propio origen (`/api`): en desarrollo la reenvía el proxy de Vite a `http://localhost:5001` (se puede cambiar con `API_URL`) y en Docker la reenvía Nginx a `boards-api`, así que no hace falta CORS.

- **Tableros:** lista de tableros y formulario para crear uno.
- **Tablero:** columnas y tarjetas, formularios para añadir columnas y tarjetas, y arrastrar tarjetas dentro de una columna o entre columnas, con ratón, táctil o teclado (espacio o Enter para coger la tarjeta, flechas para moverla entre columnas y dentro de una columna, espacio o Enter para soltarla, Escape para cancelar).
- **Movimiento optimista:** la tarjeta se mueve al soltarla y se envía la versión que tenía. Si la API responde 409, vuelve a su sitio, el tablero se recarga y aparece un aviso.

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

## Desarrollo

```bash
docker compose up -d postgres   # PostgreSQL para dotnet run
dotnet run --project src/Boards.Api
dotnet test                      # unitarios + integración (necesita Docker para Testcontainers)
cd web && npm install && npm run dev   # http://localhost:5174, con la API en marcha
cd web && npm test                     # tests de componentes
```

Para crear una migración: `dotnet tool restore` y después `dotnet ef migrations add <Nombre> -p src/Boards.Api -o Infrastructure/Migrations`.

| Proyecto de tests | Qué prueba |
| --- | --- |
| `tests/Boards.UnitTests` | Reglas del dominio con xUnit + Shouldly: posiciones, movimientos, validaciones y versiones |
| `tests/Boards.IntegrationTests` | Endpoints con `WebApplicationFactory` contra PostgreSQL en Testcontainers: CRUD, 400, 404 y 409 |
| `web/src/**/*.test.ts(x)` | Vitest + Testing Library + MSW: lista de tableros, tablero, formularios, cálculo de movimientos y deshacer el movimiento optimista ante un 409 |

También se puede abrir en GitHub Codespaces o en un Dev Container (`.devcontainer/`).
