# Kanban

[![CI](https://github.com/Rodrigo262/Kanban/actions/workflows/ci.yml/badge.svg)](https://github.com/Rodrigo262/Kanban/actions/workflows/ci.yml)

Tablero Kanban colaborativo en tiempo real: frontend en React y microservicios en ASP.NET Core, con Docker, RabbitMQ y testing. Todo el stack es gratuito y se ejecuta en local.

![Dos navegadores con el mismo tablero: Ana mueve una tarjeta y Bea la ve moverse al instante, y al revés](docs/demo.gif)

*Ana (izquierda) y Bea (derecha) tienen abierto el mismo tablero. Lo que mueve una aparece al momento en el navegador de la otra, junto con su entrada en el panel de actividad.*

## Estado

- **API de tableros:** `Boards.Api` con EF Core y PostgreSQL, API REST de tableros, columnas y tarjetas, bloqueo optimista (409 al mover con una versión antigua), tests unitarios del dominio y tests de integración con Testcontainers.
- **Frontend:** React con la lista de tableros y el tablero con drag & drop (dnd-kit), actualizaciones optimistas que se deshacen si la API responde con error o conflicto, y tests de componentes con Vitest.
- **Mensajería y tiempo real:** `Boards.Api` publica cada cambio en RabbitMQ con un Outbox transaccional; `Activity.Api` guarda el historial de cada tablero y `Realtime.Hub` lo reenvía por SignalR, de modo que el tablero y el panel de actividad se actualizan solos en todas las pestañas que lo tienen abierto. Tests de mensajería con RabbitMQ en Testcontainers.
- **Usuarios y colaboración:** cuentas con `Identity.Api` (registro, login, JWT y refresh tokens rotatorios), un `Gateway` con YARP como única entrada (valida el token y limita peticiones), tableros compartidos con miembros, asignación de tarjetas con email al asignado (`Notifications.Worker` + Mailpit), edición de tarjetas con aviso de conflicto (409) en la web y tests de arquitectura con NetArchTest.

- **Demo y tests end-to-end:** datos de ejemplo que se cargan solos al arrancar, tests con Playwright contra todo el stack en Docker (incluido el de dos navegadores: una mueve una tarjeta y la otra la ve moverse), un job de CI que los ejecuta en cada push y el GIF de arriba, grabado con un script.

Fuera del plan de momento: comentarios en tarjetas y avatares de quién está conectado al tablero.

## Arrancar

```bash
docker compose up --build
```

Abre http://localhost:5173 y entra con una de las cuentas de ejemplo:

| Cuenta | Contraseña | Qué tiene |
| --- | --- | --- |
| `ana@example.com` (Ana García) | `kanban-demo` | El tablero «Website relaunch» con cuatro columnas y tarjetas, compartido con Bea |
| `bea@example.com` (Bea Romero) | `kanban-demo` | El mismo tablero, como miembro, y uno propio, «Team offsite» |

Para ver el tiempo real, entra como Ana en una ventana y como Bea en otra de incógnito, abre «Website relaunch» en las dos y mueve una tarjeta. Si asignas una tarjeta a Bea, el email le llega a Mailpit. También puedes crear tus propias cuentas.

Los datos los carga el servicio `seed` del compose ([`tools/seed/seed.mjs`](tools/seed/seed.mjs)): se ejecuta una vez, pasa por el gateway como la web (así cada cambio publica su evento y el historial, los emails y las colas de RabbitMQ tienen contenido) y termina. Si las cuentas o el tablero ya existen no hace nada, así que puede ejecutarse otra vez sin duplicar nada: `docker compose run --rm seed`.

| Qué | URL |
| --- | --- |
| Web | http://localhost:5173 |
| Gateway (la entrada de la web) | http://localhost:5100 |
| Identity.Api (Scalar) | http://localhost:5004/scalar/v1 |
| Boards.Api (Scalar) | http://localhost:5001/scalar/v1 |
| Health check de Boards (incluye PostgreSQL) | http://localhost:5001/health |
| Activity.Api | http://localhost:5002/api/activity/boards/{boardId} |
| Realtime.Hub (SignalR) | http://localhost:5003/hubs/boards |
| RabbitMQ UI | http://localhost:15672 (`guest` / `guest`) |
| Mailpit (emails enviados) | http://localhost:8025 |

Los servicios publican también su propio puerto para abrir Scalar o llamarlos directamente al desarrollar, pero la web solo habla con el gateway. El gateway usa el 5100 porque macOS ocupa el 5000 con AirPlay.

Las migraciones se aplican solas al arrancar (`Database:MigrateOnStartup`, activo en Development y en el compose). Cada servicio con datos tiene su propia base de datos en el mismo PostgreSQL: `identity`, `boards`, `activity` y `notifications`.

> Los tableros creados antes de que existieran los miembros no tienen ninguno, así que nadie los ve. Para empezar de cero: `docker compose down -v`.

## Frontend

SPA en React 19 + TypeScript con Vite, TanStack Query, React Router, dnd-kit, SignalR y Tailwind CSS. Habla solo con su propio origen: un proxy (Vite en desarrollo, Nginx en Docker) envía `/api` y `/hubs` al gateway, que los reparte entre los servicios. Así no hace falta CORS y la cookie de sesión es de primera parte.

- **Sesión:** páginas de registro y login. El access token (15 minutos) se guarda solo en memoria y el refresh token en una cookie `httpOnly` que JavaScript no puede leer. Al cargar la página la web pide un token nuevo con esa cookie; si una petición responde 401, renueva el token una vez y la repite (varias peticiones a la vez comparten la misma renovación). SignalR envía el token con `accessTokenFactory`.

- **Tableros:** los tableros propios y los compartidos contigo, y formulario para crear uno.
- **Tablero:** columnas y tarjetas, formularios para añadir columnas y tarjetas, y arrastrar tarjetas dentro de una columna o entre columnas, con ratón, táctil o teclado (espacio para coger la tarjeta, flechas para moverla, espacio o Enter para soltarla, Escape para cancelar).
- **Personas:** el dueño añade gente por email y la quita; los miembros pueden salir del tablero.
- **Detalle de tarjeta:** al hacer clic (o Enter) se abre la tarjeta para editar título y notas y elegir a quién se asigna. Cada cambio se envía con la versión que estás viendo: si otra persona la cambió entretanto, el diálogo avisa en cuanto llega su cambio y, si guardas igualmente, la API responde 409 y el diálogo muestra su versión en vez de sobrescribirla. Las tarjetas asignadas muestran las iniciales de la persona.
- **Movimiento optimista:** la tarjeta se mueve al soltarla y se envía la versión que tenía. Si la API responde 409, vuelve a su sitio, el tablero se recarga y aparece un aviso.
- **Tiempo real:** al abrir un tablero la web se une a su grupo en Realtime.Hub. Con cada evento recarga el tablero y la actividad (salvo mientras un movimiento propio está en curso, para no deshacerlo a medias), y al reconectar se vuelve a unir y recarga lo que se haya perdido. Activity.Api y Realtime.Hub leen el mismo evento por separado, así que el aviso puede llegar antes de que Activity.Api lo haya guardado: la web vuelve a pedir la actividad (a los 250 ms, 500 ms, 1 s y 2 s) hasta que incluye ese evento. Lo descubrió el test end-to-end de los dos navegadores, que fallaba 3 de cada 15 veces.
- **Panel de actividad:** lo último que ha pasado en el tablero y quién lo hizo ("Ana moved “Login” from To do to Done"), con tiempos relativos y el estado de la conexión (Live, Connecting…, Offline).

Diseño: tarjetas como fichas de archivo (línea roja bajo el título, renglones azules en la descripción) sobre un fondo gris azulado, con Archivo como única tipografía, condensada en los títulos.

## API de Boards

Todas las rutas cuelgan de `/api/boards` y piden un access token (`Authorization: Bearer …`). Cada usuario solo ve los tableros de los que es miembro; para el resto la API responde 404, sin revelar si existen. Los errores se devuelven como Problem Details (RFC 7807).

| Método | Ruta | Qué hace |
| --- | --- | --- |
| `GET` | `/api/boards` | Lista los tableros del usuario, con su rol (`Owner` o `Member`) |
| `POST` | `/api/boards` | Crea un tablero `{ "name" }` |
| `GET` | `/api/boards/{boardId}` | Tablero con miembros, columnas y tarjetas ordenadas |
| `PUT` | `/api/boards/{boardId}` | Renombra el tablero `{ "name" }` (solo el dueño) |
| `DELETE` | `/api/boards/{boardId}` | Borra el tablero con todo su contenido (solo el dueño) |
| `GET` | `/api/boards/{boardId}/membership` | Rol del usuario en el tablero (lo usan Activity y Realtime) |
| `POST` | `/api/boards/{boardId}/members` | Añade a alguien por email `{ "email" }` (solo el dueño) |
| `DELETE` | `/api/boards/{boardId}/members/{userId}` | Quita a un miembro (el dueño) o sale del tablero (uno mismo) |
| `POST` | `/api/boards/{boardId}/columns` | Añade una columna al final `{ "title" }` |
| `PUT` | `/api/boards/{boardId}/columns/{columnId}` | Renombra una columna `{ "title" }` |
| `POST` | `/api/boards/{boardId}/columns/{columnId}/move` | Mueve una columna `{ "position" }` |
| `DELETE` | `/api/boards/{boardId}/columns/{columnId}` | Borra una columna y sus tarjetas |
| `POST` | `/api/boards/{boardId}/columns/{columnId}/cards` | Añade una tarjeta al final `{ "title", "description" }` |
| `GET` | `/api/boards/{boardId}/cards/{cardId}` | Obtiene una tarjeta |
| `PUT` | `/api/boards/{boardId}/cards/{cardId}` | Edita una tarjeta `{ "title", "description", "version" }` |
| `POST` | `/api/boards/{boardId}/cards/{cardId}/move` | Mueve una tarjeta `{ "columnId", "position", "version" }` |
| `POST` | `/api/boards/{boardId}/cards/{cardId}/assign` | Asigna la tarjeta a un miembro, o a nadie con `null` `{ "assigneeId", "version" }` |
| `DELETE` | `/api/boards/{boardId}/cards/{cardId}` | Borra una tarjeta |

Códigos de error: `400` (título vacío o demasiado largo, posición fuera de rango, JSON incompleto, asignar a quien no es miembro), `401` (sin token o caducado), `403` (acción solo del dueño), `404` (tablero, columna o tarjeta inexistente, o tablero ajeno) y `409` (versión de la tarjeta antigua, con `currentVersion` en la respuesta, o persona que ya es miembro).

### Probarlo con curl

A través del gateway, como hace la web:

```bash
G=http://localhost:5100/api
J='Content-Type: application/json'
TOKEN=$(curl -s -X POST $G/auth/register -H "$J" -d '{"email":"ana@example.com","password":"una contraseña larga","displayName":"Ana"}' | jq -r .accessToken)
A="Authorization: Bearer $TOKEN"

BOARD=$(curl -s -X POST $G/boards -H "$A" -H "$J" -d '{"name":"Sprint 1"}' | jq -r .id)
TODO=$(curl -s -X POST $G/boards/$BOARD/columns -H "$A" -H "$J" -d '{"title":"To do"}' | jq -r .id)
DONE=$(curl -s -X POST $G/boards/$BOARD/columns -H "$A" -H "$J" -d '{"title":"Done"}' | jq -r .id)
CARD=$(curl -s -X POST $G/boards/$BOARD/columns/$TODO/cards -H "$A" -H "$J" -d '{"title":"Login"}' | jq -r .id)

# Mover a "Done" con la versión 1 → 200 y la tarjeta pasa a la versión 2
curl -i -X POST $G/boards/$BOARD/cards/$CARD/move -H "$A" -H "$J" -d "{\"columnId\":\"$DONE\",\"position\":0,\"version\":1}"

# Repetir con la versión 1, ya antigua → 409 Conflict
curl -i -X POST $G/boards/$BOARD/cards/$CARD/move -H "$A" -H "$J" -d "{\"columnId\":\"$TODO\",\"position\":0,\"version\":1}"

# Sin token → 401, y el gateway no llega a llamar a Boards.Api
curl -i $G/boards
```

También hay un archivo [`Boards.Api.http`](src/Boards.Api/Boards.Api.http) con una petición por endpoint.

### Diseño

- `Boards.Api` es un solo proyecto con capas por carpeta y namespace: `Domain` (agregado `Board` con `Column` y `Card`, sin dependencias de EF ni de ASP.NET Core), `Application` (casos de uso y DTOs), `Infrastructure` (EF Core, migraciones), `Endpoints` y `Middleware`. La regla "el dominio no depende de la infraestructura" la comprueba `tests/Architecture.Tests` con NetArchTest.
- Las posiciones de columnas y tarjetas empiezan en 0 y son consecutivas: al mover o borrar, el dominio renumera la columna de origen y la de destino.
- Permisos: el agregado `Board` tiene sus miembros (`Owner` o `Member`) y decide quién puede hacer qué: cualquier miembro edita columnas y tarjetas, solo el dueño renombra, borra o gestiona personas, el dueño no puede salir y al quitar a alguien sus tarjetas quedan sin asignar. `Boards.Api` guarda una copia de los usuarios (`users`) que llena al recibir `UserRegistered`, para buscar por email y mostrar nombres sin llamar a Identity.
- Bloqueo optimista: cada tarjeta tiene una `Version` que sube al editarla, moverla o asignarla (no cuando se renumera porque se mueve otra). El cliente envía la versión que conoce; si no coincide, el dominio responde 409. Además, `Version` es token de concurrencia de EF Core, así que dos peticiones simultáneas con la misma versión también acaban en un 200 y un 409.

## Identidad, gateway y notificaciones

```
navegador ──▶ Nginx (web) ──▶ Gateway (YARP) ──┬─ /api/auth/**      ▶ Identity.Api   (sin token; login y registro, 10 por minuto e IP)
                                               ├─ /api/boards/**    ▶ Boards.Api     (token obligatorio)
                                               ├─ /api/activity/**  ▶ Activity.Api   (token obligatorio)
                                               └─ /hubs/**          ▶ Realtime.Hub   (token obligatorio, WebSocket)
```

- **Identity.Api:** registro, login, `refresh`, `logout` y `me` bajo `/api/auth`. Las contraseñas se guardan con `PasswordHasher` de ASP.NET Core Identity (PBKDF2) y un email desconocido tarda lo mismo que una contraseña errónea, para no revelar qué emails existen. Al registrarse publica `UserRegistered` (por el Outbox, en el exchange `identity.events`).
- **Tokens:** el access token es un JWT HS256 de 15 minutos con `sub`, `email` y `name`. El refresh token es un valor aleatorio de 14 días que va en la cookie `kanban_refresh` (`httpOnly`, `SameSite=Strict`, solo para `/api/auth`) y en la base de datos solo se guarda su hash SHA-256. Rota en cada uso: si alguien reutiliza uno ya usado (señal de robo), se revoca toda la familia de tokens de esa sesión.
- **Gateway:** YARP reenvía cada ruta a su servicio. Rechaza con 401 las rutas protegidas sin un token válido antes de que lleguen a los servicios y limita las peticiones: ventana fija de 10 por minuto e IP en el login y el registro (contra el ataque de fuerza bruta a contraseñas) y token bucket en el resto, por usuario o, sin token, por IP. `refresh` y `logout` van con el resto: la web renueva el token en cada carga de página y, si contaran como logins, recargar diez veces en un minuto daría un 429. El límite de login se cambia con `AUTH_RATE_LIMIT` en el compose (los tests end-to-end lo suben); al superarlo responde 429 con `Retry-After`. Detrás de Nginx toma la IP de `X-Forwarded-For`, confiando solo en el último salto.
- **Defensa en profundidad:** cada servicio vuelve a validar el token, así que llamarlos directamente sin pasar por el gateway no salta la seguridad. `Activity.Api` y `Realtime.Hub` no saben quién es miembro de qué: preguntan a `Boards.Api` (`/membership`) con el token del usuario y cachean la respuesta 30 segundos. Un usuario solo puede unirse al grupo SignalR de los tableros a los que pertenece.
- **Notifications.Worker:** escucha `board.card.assigned` en su cola `notifications` y envía con MailKit un email al nuevo asignado con el enlace al tablero. No envía nada si te asignas a ti mismo o se quita la asignación, y `processed_messages` evita emails duplicados si RabbitMQ entrega el mensaje dos veces. En local los emails los recoge Mailpit.

Limitaciones conocidas:

- La clave de firma es simétrica y la comparten todos los servicios (`Jwt__SigningKey` en el compose, solo para local). Con claves asimétricas (RS256 + JWKS) solo Identity podría firmar.
- La cookie lleva `Secure` solo cuando la petición llega por HTTPS; en local va por HTTP.
- No hay verificación de email ni recuperación de contraseña.

## Mensajería

```
Boards.Api ──(misma transacción)──▶ outbox_messages ──▶ OutboxDispatcher ──▶ exchange boards.events (topic)
                                                                                 │ board.#
                                                        ┌────────────────────────┴────────────────────┐
                                                        ▼                                             ▼
                                                 cola activity                                 cola realtime
                                                        ▼                                             ▼
                                         Activity.Api (historial)                     Realtime.Hub ──SignalR──▶ navegadores
```

- **Contratos:** `src/BuildingBlocks` tiene los eventos (`CardMoved`, `CardAssigned`, `MemberAdded`, `UserRegistered`…), el cliente de RabbitMQ (RabbitMQ.Client, sin MassTransit), el Outbox y la configuración de JWT común. Los eventos de tableros van al exchange `boards.events` con routing keys como `board.card.moved` o `board.member.added`, y los de usuarios a `identity.events` (`user.registered`). Cada evento lleva quién lo hizo (`ActorId`, `ActorName`).
- **Outbox transaccional:** `Boards.Api` no publica directamente. Guarda el evento en `outbox_messages` en la misma transacción que el cambio, así que no hay cambios sin evento ni eventos de cambios que no llegaron a guardarse. Un proceso en segundo plano lee los pendientes (`FOR UPDATE SKIP LOCKED`, para poder tener varias instancias), los publica con confirmación del broker y los marca como publicados. Si RabbitMQ está caído, los eventos esperan en la tabla.
- **Consumidores:** cada uno tiene su cola durable con ACK manual y procesa cada mensaje en su propio scope de DI.
  - **Reintentos con espera:** si el handler falla, el mensaje se reenvía a `{cola}.retry.N`, que tiene un TTL y lo devuelve a la cola principal al expirar (1 s, 5 s y 30 s en `activity`).
  - **Dead Letter Queue:** agotados los reintentos, o si el mensaje no se puede leer, va a `{cola}.dlq` para revisarlo en la UI de RabbitMQ.
- **Idempotencia:** RabbitMQ entrega "al menos una vez". `Activity.Api` (y `Notifications.Worker`) guarda el id de cada mensaje procesado en `processed_messages`, en la misma transacción que la entrada del historial, y descarta los duplicados.
- **Tiempo real:** `Realtime.Hub` no guarda nada; reenvía cada evento al grupo SignalR del tablero (`board:{id}`) como `boardEvent`.

## Desarrollo

```bash
docker compose up -d postgres rabbitmq mailpit   # dependencias para dotnet run
dotnet run --project src/Gateway                 # http://localhost:5100
dotnet run --project src/Identity.Api            # http://localhost:5004
dotnet run --project src/Boards.Api              # http://localhost:5001
dotnet run --project src/Activity.Api            # http://localhost:5002
dotnet run --project src/Realtime.Hub            # http://localhost:5003
dotnet run --project src/Notifications.Worker    # sin HTTP salvo /health (5005)
dotnet test                      # unitarios + integración (necesita Docker para Testcontainers)
cd web && npm install && npm run dev   # http://localhost:5174, con el gateway en marcha
cd web && npm test                     # tests de componentes
```

### Tests end-to-end

Están en `tests/e2e` (Playwright, Chromium) y se ejecutan contra todo el stack en Docker, sin nada simulado:

```bash
AUTH_RATE_LIMIT=1000 docker compose up -d --build   # cada test registra cuentas desde la misma IP
cd tests/e2e && npm ci && npx playwright install chromium
npx playwright test             # o --headed para verlos, --repeat-each=5 para buscar tests inestables
```

| Test | Qué comprueba |
| --- | --- |
| `realtime.spec.ts` | Dos navegadores con dos usuarios en el mismo tablero: Ana arrastra una tarjeta con el ratón y en el navegador de Bea pasa a la otra columna (con la versión 2) y aparece en su panel de actividad; una tarjeta que añade Bea aparece en el de Ana |
| `conflict.spec.ts` | El 409 visto desde la web: Bea no recibe eventos en vivo, Ana mueve la tarjeta por la API y Bea la arrastra con la versión vieja; la tarjeta vuelve, sale el aviso y el tablero muestra el cambio de Ana |
| `auth.spec.ts` | Registro, la sesión sigue tras recargar, cerrar sesión, contraseña errónea y login |
| `demo-data.spec.ts` | La cuenta de ejemplo ve «Website relaunch» con sus columnas, tarjetas y a Bea |

Cada test crea sus propios usuarios y tableros con emails únicos, así que no dependen del estado de la base de datos y pueden ejecutarse en paralelo. Los usuarios se registran con el cliente HTTP del propio contexto del navegador, que comparte las cookies: la página arranca ya con sesión, sin pasar por el formulario. El arrastre se hace con el ratón de verdad, moviéndolo poco a poco porque dnd-kit solo empieza a arrastrar tras 5 px.

En la CI, el job `e2e` levanta el compose, espera a que los datos de ejemplo estén cargados, ejecuta los tests y, si fallan, guarda el informe de Playwright (con trazas y capturas) y los logs de los servicios.

### GIF de la demo

```bash
docker compose up -d
cd tests/e2e && node demo/record-demo.mjs   # necesita ffmpeg; genera docs/demo.gif
```

El script entra como Ana y Bea en dos navegadores, crea un tablero «Launch week» (borra el de la vez anterior), graba cómo cada una mueve una tarjeta y cómo aparece en la otra, y une los dos vídeos en un GIF.

Para crear una migración: `dotnet tool restore` y después `dotnet ef migrations add <Nombre> -p src/Boards.Api -o Infrastructure/Migrations` (o el proyecto del servicio que toque: `Identity.Api`, `Activity.Api`, `Notifications.Worker`).

| Proyecto de tests | Qué prueba |
| --- | --- |
| `tests/Boards.UnitTests` | Reglas del dominio con xUnit + Shouldly: posiciones, movimientos, validaciones y versiones |
| `tests/Boards.IntegrationTests` | Endpoints con `WebApplicationFactory` contra PostgreSQL y RabbitMQ en Testcontainers: CRUD, 400, 401, 403, 404, 409, miembros, asignación, que un usuario no ve tableros ajenos y que cada cambio se publica (y un 409 no publica nada) |
| `tests/Identity.IntegrationTests` | Registro, login, email repetido, validación, rotación del refresh token, reutilización de un token ya usado (revoca la sesión), logout y `UserRegistered` en el Outbox |
| `tests/Gateway.IntegrationTests` | Contra un backend falso: 401 sin token o con firma falsa sin llegar al servicio, token en la query string para `/hubs`, 404 en rutas desconocidas, 429 al pasar el límite de login y que renovar el token no gasta ese límite |
| `tests/Notifications.IntegrationTests` | Con Mailpit en Testcontainers: el asignado recibe el email con el enlace, el título va escapado en el HTML, un duplicado envía un solo email y asignarse a uno mismo o desasignar no envía nada |
| `tests/Architecture.Tests` | NetArchTest: el dominio de Boards no depende de EF Core, ASP.NET Core ni de otras capas, los endpoints no tocan la base de datos, los servicios no se referencian entre sí y cada evento es un record sellado con routing key |
| `tests/Activity.IntegrationTests` | `CardMoved` llega al historial, el historial exige token y ser miembro, un duplicado se guarda una sola vez, un mensaje ilegible va a la DLQ, un fallo se reintenta con espera y uno persistente acaba en la DLQ |
| `tests/Realtime.IntegrationTests` | Un evento publicado en RabbitMQ llega por SignalR solo a los clientes de ese tablero; sin token no se conecta y sin ser miembro no se une |
| `tests/e2e` | Playwright contra el stack completo (ver arriba) |
| `web/src/**/*.test.ts(x)` | Vitest + Testing Library + MSW: lista de tableros, tablero, formularios, cálculo de movimientos, deshacer el movimiento optimista ante un 409, panel de actividad, conexión en tiempo real (con un `HubConnection` falso, incluido volver a pedir la actividad hasta que llega el evento), login, registro, renovación del token ante un 401, personas del tablero y detalle de tarjeta con asignación y 409 |

También se puede abrir en GitHub Codespaces o en un Dev Container (`.devcontainer/`): trae .NET 10, Node 22, Docker y Chromium para Playwright, y redirige los puertos de la web, el gateway, RabbitMQ y Mailpit.
