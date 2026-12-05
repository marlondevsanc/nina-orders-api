# Nina Orders API

API de gestión de pedidos, clientes, productos y pagos para emprendimiento (moneda única NIO/`C$`, zona horaria `America/Managua`).

Repositorio en **FASE 2 de 10** (andamiaje/skeleton). El diseño completo está en [`docs/fase-1-auditoria-arquitectura.md`](docs/fase-1-auditoria-arquitectura.md) y el informe de esta fase en [`docs/fase-2-andamiaje.md`](docs/fase-2-andamiaje.md).

## Stack

- .NET 10 (LTS) — fijado en `global.json`
- Clean Architecture: `Nina.Domain` → `Nina.Application` → `Nina.Infrastructure` → `Nina.Api`
- CQRS con [`Mediator`](https://github.com/martinothamar/Mediator) (MIT, D-01) — se integra en la FASE 5
- Serilog, ProblemDetails, OpenAPI 3.1 + Swagger UI (solo Development, D-02)
- Pruebas: xUnit v3 + Microsoft.Testing.Platform + Shouldly
- PostgreSQL 16 vía `docker-compose.yml`

## Requisitos

- [.NET SDK 10](https://dotnet.microsoft.com/download) (la versión exacta se resuelve desde `global.json`)
- Docker Desktop (opcional; solo para `docker compose`)

## Comandos

```bash
dotnet restore Nina.sln
dotnet build Nina.sln -c Release
dotnet test --solution Nina.sln -c Release

dotnet run --project src/Nina.Api        # Development en http://localhost:5088
```

## Endpoints

| Endpoint | Disponibilidad |
|---|---|
| `GET /health` | Todos los entornos |
| `GET /openapi/v1.json` | Solo Development |
| `GET /swagger` (Swagger UI) | Solo Development |

## Docker

```bash
cp .env.example .env    # ajustar credenciales antes de usarlas en serio
docker compose up --build
```

Expone la API en `${API_PORT:-8080}` y PostgreSQL 16 en `${POSTGRES_PORT:-5432}` (healthcheck incluido, volumen con nombre).

## Estructura

```
Nina.sln
global.json                 # SDK 10 + runner de pruebas MTP
Directory.Build.props       # Nullable, ImplicitUsings
Directory.Packages.props    # versiones de paquetes centralizadas (CPM)
src/
  Nina.Domain/              # agregados, reglas de negocio (sin dependencias)
  Nina.Application/         # commands/queries CQRS → Domain
  Nina.Infrastructure/      # persistencia, configuración EF → Application, Domain
  Nina.Api/                 # endpoints, Serilog, OpenAPI, health, CORS
tests/
  Nina.UnitTests/           # reglas de dominio
  Nina.IntegrationTests/    # API end-to-end (WebApplicationFactory)
  Nina.ArchitectureTests/   # grafo de referencias entre proyectos
```

## Estado de las fases

| Fase | Estado |
|---|---|
| 1 Auditoría y diseño | ✅ `docs/fase-1-auditoria-arquitectura.md` (revisión 1.3) |
| 2 Andamiaje | ✅ `docs/fase-2-andamiaje.md` |
| 3–10 | ⏳ pendientes |
