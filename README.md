# Kanban

Tablero Kanban colaborativo en tiempo real: frontend en React y microservicios en ASP.NET Core, con Docker, RabbitMQ y testing. Todo el stack es gratuito y se ejecuta en local.

## Estado

Esqueleto inicial: `Boards.Api` (solo `/health`), frontend React + Vite y la infraestructura en Docker. El resto de servicios (Identity, Activity, Notifications, Realtime.Hub y Gateway) llegará en las próximas semanas.

## Arrancar

```bash
docker compose up --build
```

| Qué | URL |
| --- | --- |
| Web | http://localhost:5173 |
| Boards.Api | http://localhost:5001/health |
| RabbitMQ UI | http://localhost:15672 (`guest` / `guest`) |
| Mailpit | http://localhost:8025 |

## Desarrollo

```bash
dotnet test
cd web && npm install && npm run dev
```

También se puede abrir en GitHub Codespaces o en un Dev Container (`.devcontainer/`).
