# FASE 2 — Andamiaje (skeleton)

> Informe técnico de la FASE 2 del plan unificado de 10 fases (`docs/fase-1-auditoria-arquitectura.md`, §16).
> Fecha de ejecución: 2026-12-04. Revisión del documento FASE 1: 1.3.

---

## 1. Objetivo y alcance

Construir el andamiaje mínimo del repositorio según lo aprobado en la FASE 1: solución .NET 10 con 4 proyectos de `src` + 3 proyectos de test, configuración global, Serilog, ProblemDetails, OpenAPI con UI, health checks, CORS, plantillas Docker y CI mínimo — **sin lógica de negocio**.

**Criterios de finalización de §16 (FASE 2):** `dotnet build` limpio, `dotnet test` verde, API responde `/health` y `/openapi/v1.json`. ✅ Cumplidos (secciones 14–17).

## 2. Decisiones aprobadas antes de iniciar

Las tres decisiones bloqueantes de la FASE 1 (§Resumen ejecutivo, §19.6) fueron resueltas por el propietario al inicio de esta fase:

| ID | Decisión | Resolución |
|---|---|---|
| **D-15** | Instalación del SDK .NET 10 | **Aprobada** — instalación vía winget autorizada explícitamente |
| **D-01** | Mediador CQRS | **`Mediator` de martinothamar (MIT)** — paquetes `Mediator.Abstractions` + `Mediator.SourceGenerator` fijados en CPM; el `PackageReference` se conecta en la FASE 5 |
| **D-02** | UI de OpenAPI | **Swagger UI** (`Swashbuckle.AspNetCore.SwaggerUI`) — elección del propietario, **sustituye la recomendación (a) Scalar** de la FASE 1 |

## 3. Instalación del SDK .NET 10 (D-15)

Comando ejecutado (salida real):

```
> winget install --id Microsoft.DotNet.SDK.10 --silent --accept-package-agreements --accept-source-agreements

Encontrado Microsoft .NET SDK 10.0 [Microsoft.DotNet.SDK.10] Versión 10.0.404
El propietario de esta aplicación le concede una licencia.
Microsoft no es responsable, ni tampoco concede ninguna licencia de paquetes de terceros.
Descargando https://download.microsoft.com/download/a45387e5-e2f1-4ab3-808f-96d2e6f109cc/638cfd74-d0f4-4385-a792-030dac790081/dotnet-sdk-10.0.404-win-x64.exe
El hash del instalador se verificó correctamente
Iniciando instalación de paquete...
Instalado correctamente
```

Verificación post-instalación:

```
> dotnet --list-sdks
8.0.404 [C:\Program Files\dotnet\sdk]
10.0.404 [C:\Program Files\dotnet\sdk]

> dotnet --list-runtimes
Microsoft.AspNetCore.App 8.0.11 [C:\Program Files\dotnet\shared\Microsoft.AspNetCore.App]
Microsoft.AspNetCore.App 10.0.15 [C:\Program Files\dotnet\shared\Microsoft.AspNetCore.App]
Microsoft.NETCore.App 8.0.11 [C:\Program Files\dotnet\shared\Microsoft.NETCore.App]
Microsoft.NETCore.App 10.0.15 [C:\Program Files\dotnet\shared\Microsoft.NETCore.App]
Microsoft.WindowsDesktop.App 8.0.11 [C:\Program Files\dotnet\shared\Microsoft.WindowsDesktop.App]
Microsoft.WindowsDesktop.App 10.0.15 [C:\Program Files\dotnet\shared\Microsoft.WindowsDesktop.App]
```

El SDK 8.0.404 anterior **se conserva** (instalación side-by-side, no se desinstaló nada).

## 4. Versiones de paquetes (verificadas en nuget.org)

Todas las versiones se consultaron en la API de nuget.org (`/v3-flatcontainer/…/index.json` y nuspecs) antes de fijarlas; ninguna fue inventada:

| Paquete | Versión fijada | Verificación |
|---|---|---|
| `Microsoft.AspNetCore.OpenApi` | **10.0.15** | Versión que fija la plantilla `dotnet new webapi` del SDK 10.0.404; coincide con el runtime instalado |
| `Swashbuckle.AspNetCore.SwaggerUI` | **11.0.1** | nuspec: `targetFramework="net10.0"`, licencia **MIT** |
| `Serilog.AspNetCore` | **11.0.1** | nuspec: `targetFramework="net10.0"`, licencia **Apache-2.0**; incluye sinks Console y File |
| `Mediator.Abstractions` / `Mediator.SourceGenerator` | **3.0.2** | Última versión estable publicada (3.1.0 sólo va en RC). **Ojo:** el ID `Mediator` en nuget.org es un paquete ajeno de 2012; el proyecto de martinothamar publica como `Mediator.*` (MIT, verificado en su README) |
| `xunit.v3` | **4.0.4** | Última estable; nuspec Apache-2.0; usa `xunit.v3.mtp-v2` (Microsoft.Testing.Platform) |
| `Shouldly` | **4.3.0** | Última estable; nuspec: licencia **BSD-3-Clause** |
| `Microsoft.AspNetCore.Mvc.Testing` | **10.0.15** | Última estable 10.0.x; coincide con el runtime 10.0.15 instalado |
| `Microsoft.NET.Test.Sdk` / `xunit.runner.visualstudio` | **no usados** | Ver decisión MTP en §7 |

**FluentAssertions descartado** (§13.3 pedía verificar la licencia antes de fijar): su última versión es de licencia comercial dual (Xceed) — se usó **Shouldly (BSD-3-Clause)** en su lugar.

## 5. Estructura creada

```
nina-orders-api/
├── Nina.sln                          # formato clásico (la plantilla del SDK 10 por defecto genera .slnx; se usó -f sln)
├── global.json                       # SDK 10.0.100 (rollForward latestFeature) + test.runner MTP
├── Directory.Build.props             # Nullable + ImplicitUsings para todos los proyectos
├── Directory.Packages.props          # CPM habilitado, 8 versiones centralizadas
├── .editorconfig                     # estilo base (utf-8, indent 4, orden de usings)
├── .gitignore                        # bin/obj/.env/IDE
├── README.md                         # quickstart, endpoints, estado de fases
├── Dockerfile                        # multi-stage sdk:10.0 → aspnet:10.0
├── docker-compose.yml                # postgres:16-alpine (healthcheck+volumen) + api
├── .env.example                      # placeholders, sin credenciales reales
├── .github/workflows/ci.yml          # restore + build + test (sin deploy)
├── docs/
│   ├── fase-1-auditoria-arquitectura.md   # intacto (no modificado)
│   └── fase-2-andamiaje.md                # este informe
├── src/
│   ├── Nina.Domain/                  # classlib vacía, sin referencias
│   ├── Nina.Application/             # → Nina.Domain
│   ├── Nina.Infrastructure/          # → Nina.Application, Nina.Domain
│   └── Nina.Api/                     # web; → Nina.Application, Nina.Infrastructure
└── tests/
    ├── Nina.UnitTests/               # → Domain, Application
    ├── Nina.IntegrationTests/        # → Api (+ Mvc.Testing)
    └── Nina.ArchitectureTests/       # sin referencias a src (lee los .csproj)
```

Referencias entre proyectos (§8 de la FASE 1) — verificadas por test (sección 10):

| Proyecto | ProjectReference | PackageReference |
|---|---|---|
| `Nina.Domain` | — | — |
| `Nina.Application` | Domain | — |
| `Nina.Infrastructure` | Application, Domain | — |
| `Nina.Api` | Application, Infrastructure | OpenApi, Serilog.AspNetCore, SwaggerUI |
| `Nina.UnitTests` | Domain, Application | xunit.v3, Shouldly |
| `Nina.IntegrationTests` | Api | xunit.v3, Shouldly, Mvc.Testing |
| `Nina.ArchitectureTests` | — | xunit.v3, Shouldly |

## 6. Configuración global

**`global.json`** — fija el SDK y activa el runner de pruebas:

```json
{
  "sdk": {
    "version": "10.0.100",
    "rollForward": "latestFeature",
    "allowPrerelease": false
  },
  "test": {
    "runner": "Microsoft.Testing.Platform"
  }
}
```

- `10.0.100 + latestFeature`: acepta cualquier SDK 10.0.x instalado (10.0.404 en esta máquina; también funcionará en CI con `10.0.x`), falla claro si sólo hay SDK 8.
- Sección `test`: convierte `dotnet test` al modo **Microsoft.Testing.Platform** (nativo de xunit.v3 4.x en .NET 10). Verificado empíricamente: sin esta sección, `dotnet test` falla con `error: Testing with VSTest target is no longer supported by Microsoft.Testing.Platform on .NET 10 SDK and later`.

**`Directory.Build.props`** — `Nullable=enable`, `ImplicitUsings=enable` en los 7 proyectos.

**`Directory.Packages.props`** — `ManagePackageVersionsCentrally=true` con las 8 versiones de la tabla §4. Los `.csproj` declaran `PackageReference` **sin** `Version`.

## 7. Decisiones técnicas tomadas durante el andamiaje

| Tema | Decisión | Motivo |
|---|---|---|
| Formato de pruebas | **xunit.v3 4.0.4 + MTP** (sin `Microsoft.NET.Test.Sdk` ni adaptador VSTest) | xunit.v3 4.x sólo publica el runner MTP; en .NET 10 el modo VSTest para proyectos MTP está obsoleto (error literal al intentarlo). Comandos: `dotnet test --solution Nina.sln`, `dotnet test --project …` |
| `/openapi/v1.json` | Se publica **en todos los entornos** | Es un endpoint requerido sin calificativo de entorno; la restricción de §12/D-12 aplica a la **UI** |
| Swagger UI | **Sólo Development** (`if (app.Environment.IsDevelopment())`) | D-12 / requisito de fase; verificado con test 404 en Production |
| `/health` | `AddHealthChecks` + `MapHealthChecks("/health")` | Requisito de fase |
| CORS | Política `NinaCors`: `AllowAnyOrigin` + header + method | Baseline de andamiaje: aún no hay endpoints sensibles ni frontend conocido; se restringe por orígenes configurados en la FASE 5/6 |
| ProblemDetails | `AddProblemDetails()` + `UseExceptionHandler()` | Contratos de error completos en la FASE 5 (§16) |
| Serilog | `UseSerilog` con `ReadFrom.Configuration` + sink Console; niveles en `appsettings*.json` | §13.1; la redacción de PII llega en FASE 10 (R7) |
| HTTPS | Sin `UseHttpsRedirection` | No hay TLS configurado en dev ni en el contenedor (puerto 8080 HTTP); evita el warning "Failed to determine the https port" |
| EF Core / Npgsql | **No instalados** | El andamiaje no los necesita; entran en la FASE 4 (§16) |
| `Mediator` | Fijado en CPM, **sin** `PackageReference` aún | El source generator corre en FASE 5 con los primeros handlers; evitar warnings de generador vacío ahora |
| Puerto dev | `launchSettings.json` → `http://localhost:5088` | Puerto no habitual, evita colisiones con 5000/5001 |

## 8. API skeleton — composición de `Program.cs`

Orden del pipeline: Serilog (bootstrap + `UseSerilog`) → `AddProblemDetails` → `AddHealthChecks` → `AddOpenApi` → `AddCors` → `UseExceptionHandler` → `UseCors` → Swagger UI (sólo Development) → `MapOpenApi` → `MapHealthChecks("/health")` → `public partial class Program` (para `WebApplicationFactory`).

Endpoints resultantes:

| Endpoint | Development | Production |
|---|---|---|
| `GET /health` | 200 `Healthy` | 200 `Healthy` |
| `GET /openapi/v1.json` | 200 OpenAPI 3.1.1 | 200 |
| `GET /swagger/index.html` | 200 (Swagger UI) | **404** |

## 9. Pruebas creadas (19, todas con aserciones reales)

| Proyecto | # | Qué verifica |
|---|---|---|
| `Nina.ArchitectureTests` | 11 | Domain sin `ProjectReference` ni `PackageReference`; Application→sólo Domain; Infrastructure→Application+Domain; Api→Application+Infrastructure **sin** Domain directo; referencias de los 3 proyectos de test; los 7 proyectos apuntan a `net10.0`; paquetes de Api exactamente {OpenApi, Serilog, SwaggerUI}; CPM activo con `Mediator.*` y `xunit.v3` fijados (D-01); `global.json` con SDK 10 y runner MTP |
| `Nina.UnitTests` | 2 | `Nina.Domain.dll` sólo referencia ensamblados de la BCL (`System*`/`netstandard`/`Microsoft.CSharp`); y explícitamente **no** EntityFramework, Npgsql, Microsoft.AspNetCore, Mediator ni Serilog |
| `Nina.IntegrationTests` | 6 | `WebApplicationFactory<Program>`: `/health` 200 en dev; documento OpenAPI válido (3.x, `info`, `paths`); Swagger UI 200 en dev; Swagger UI **404 en producción**; `/health`+`/openapi` siguen vivos en producción; ruta inexistente → 404 |

No hay tests vacíos. Los tests de arquitectura leen los `.csproj` reales desde la raíz del repo (localizada subiendo desde el directorio de salida hasta `Nina.sln`), de modo que detectan cualquier cambio futuro en el grafo de referencias.

## 10. Docker

- **`Dockerfile`** multi-stage: `mcr.microsoft.com/dotnet/sdk:10.0` (restore por capas + publish Release) → `mcr.microsoft.com/dotnet/aspnet:10.0` (`ASPNETCORE_URLS=http://+:8080`, `EXPOSE 8080`).
- **`docker-compose.yml`**: `postgres:16-alpine` con `healthcheck` (`pg_isready`), volumen con nombre `nina-postgres-data`, puertos configurables por variables (`POSTGRES_PORT`, `API_PORT`); servicio `api` que construye el `Dockerfile`, espera el healthcheck de PostgreSQL y recibe `ConnectionStrings__Postgres` (plantilla lista para la FASE 4).
- **`.env.example`**: sólo placeholders de desarrollo (`nina`/`nina`); `.env` está en `.gitignore`.
- **Validación ejecutada** (CLI instalado, daemon apagado — no hizo falta encenderlo):

```
> docker compose config --quiet
docker compose config: VALID
> docker compose config --services
postgres
api
```

## 11. CI (`.github/workflows/ci.yml`)

Workflow `CI` en `push`/`pull_request` a `main`: `actions/checkout@v4` → `actions/setup-dotnet@v4` (`dotnet-version: 10.0.x`) → `dotnet restore Nina.sln` → `dotnet build Nina.sln -c Release --no-restore` → `dotnet test --solution Nina.sln -c Release --no-build`. **Sin despliegues.** Los tres comandos fueron ejecutados localmente con exactamente esta forma (secciones 14–16) para garantizar que son válidos.

## 12. README.md

Quickstart en español: stack, requisitos, comandos (`restore`/`build`/`test`/`run`), tabla de endpoints con disponibilidad por entorno, uso de Docker, árbol de estructura y estado de las 10 fases.

## 13. Comandos ejecutados — resumen veraz

Sólo se ejecutaron comandos reales sobre este repo; ninguno existía antes de esta fase. Resultados completos en §14–§17. No se modificó ni sobrescribió ningún archivo previo (`docs/fase-1-auditoria-arquitectura.md` intacto), no se reinició ni detuvo ningún servicio (Docker Desktop sigue apagado; PostgreSQL 16 local intacto).

## 14. Salida real — `dotnet --list-sdks` y `dotnet --version`

```
> dotnet --list-sdks
8.0.404 [C:\Program Files\dotnet\sdk]
10.0.404 [C:\Program Files\dotnet\sdk]

> dotnet --version
10.0.404
```

(`dotnet --version` respeta `global.json`: resuelve 10.0.404.)

## 15. Salida real — `dotnet restore Nina.sln`

```
  Determinando los proyectos que se van a restaurar...
  Se ha restaurado ...\src\Nina.Domain\Nina.Domain.csproj (en 105 ms).
  Se ha restaurado ...\src\Nina.Application\Nina.Application.csproj (en 107 ms).
  Se ha restaurado ...\src\Nina.Infrastructure\Nina.Infrastructure.csproj (en 107 ms).
  Se ha restaurado ...\tests\Nina.UnitTests\Nina.UnitTests.csproj (en 5.03 s).
  Se ha restaurado ...\tests\Nina.ArchitectureTests\Nina.ArchitectureTests.csproj (en 5.03 s).
  Se ha restaurado ...\src\Nina.Api\Nina.Api.csproj (en 6.98 s).
  Se ha restaurado ...\tests\Nina.IntegrationTests\Nina.IntegrationTests.csproj (en 6.98 s).
```

Los 7 proyectos restaurados, sin errores ni warnings.

## 16. Salida real — `dotnet build Nina.sln -c Release --no-restore`

```
  Nina.ArchitectureTests -> ...\tests\Nina.ArchitectureTests\bin\Release\net10.0\Nina.ArchitectureTests.dll
  Nina.Domain -> ...\src\Nina.Domain\bin\Release\net10.0\Nina.Domain.dll
  Nina.Application -> ...\src\Nina.Application\bin\Release\net10.0\Nina.Application.dll
  Nina.Infrastructure -> ...\src\Nina.Infrastructure\bin\Release\net10.0\Nina.Infrastructure.dll
  Nina.UnitTests -> ...\tests\Nina.UnitTests\bin\Release\net10.0\Nina.UnitTests.dll
  Nina.Api -> ...\src\Nina.Api\bin\Release\net10.0\Nina.Api.dll
  Nina.IntegrationTests -> ...\tests\Nina.IntegrationTests\bin\Release\net10.0\Nina.IntegrationTests.dll

Compilación correcta.
    0 Advertencia(s)
    0 Errores

Tiempo transcurrido 00:00:02.33
```

Nota: la primera compilación emitió 10 warnings `xUnit1051` (faltaba `TestContext.Current.CancellationToken` en las llamadas async); se corrigió el código y la compilación quedó en **0 warnings / 0 errores**.

## 17. Salida real — `dotnet test --solution Nina.sln -c Release --no-build`

```
Ejecutando pruebas desde ...\tests\Nina.ArchitectureTests\bin\Release\net10.0\Nina.ArchitectureTests.dll (net10.0|x64)
Ejecutando pruebas desde ...\tests\Nina.UnitTests\bin\Release\net10.0\Nina.UnitTests.dll (net10.0|x64)
Ejecutando pruebas desde ...\tests\Nina.IntegrationTests\bin\Release\net10.0\Nina.IntegrationTests.dll (net10.0|x64)
...Nina.UnitTests.dll (net10.0|x64) correcto (845ms)
...Nina.ArchitectureTests.dll (net10.0|x64) correcto (887ms)
...Nina.IntegrationTests.dll (net10.0|x64) correcto (1s 695ms)

Resumen de la serie de pruebas: Correcta!
  total: 19
  error: 0
  correcto: 19
  omitido: 0
  duración: 2s 257ms
```

**19/19 en verde.**

## 18. Salida real — smoke test en vivo (Kestrel)

**Development** (`ASPNETCORE_ENVIRONMENT=Development`, `http://localhost:5088`):

```
=== GET /health ===
Status: 200 | Body: Healthy
=== GET /openapi/v1.json ===
Status: 200 | Content-Type: application/json;charset=utf-8
Body (first 300 chars): {
  "openapi": "3.1.1",
  "info": {
    "title": "Nina.Api | v1",
    "version": "1.0.0"
  },
  "servers": [
    {
      "url": "http://localhost:5088/"
    }
  ],
  "paths": { }
}
=== GET /swagger/index.html ===
Status: 200 | Contains swagger-ui: True
=== API log (first lines) ===
[23:32:10 INF] Starting Nina API
[23:32:11 INF] Now listening on: http://localhost:5088
[23:32:11 INF] Application started. Press Ctrl+C to shut down.
[23:32:11 INF] Hosting environment: Development
[23:32:11 INF] Content root path: ...\nina-orders-api
```

`paths: { }` es esperado: aún no existen endpoints de negocio; los endpoints de health/openapi no se autodescriben en el documento (comportamiento de `MapOpenApi`/health checks).

**Production** (mismo binario, `ASPNETCORE_ENVIRONMENT=Production`, puerto 5089):

```
=== Production: GET /health ===
Status: 200 | Body: Healthy
=== Production: GET /swagger/index.html ===
Status: 404 (NotFound)
=== Production: GET /openapi/v1.json ===
Status: 200
```

La API se detuvo después de cada prueba; no quedó ningún proceso escuchando.

## 19. Estado de Git

```
> git status --short
?? .editorconfig
?? .env.example
?? .github/
?? .gitignore
?? Directory.Build.props
?? Directory.Packages.props
?? Dockerfile
?? Nina.sln
?? README.md
?? docker-compose.yml
?? docs/
?? global.json
?? src/
?? tests/
```

Todo es **nuevo** (`??`): no se modificó ni eliminó ningún archivo preexistente. La rama `main` sigue sin commits (ninguno se creó — no estaba solicitado).

## 20. Restricciones cumplidas

- ✅ Sólo FASE 2: sin lógica de negocio (sin clientes/productos/pedidos/pagos/auth/JWT/migraciones/seeds/endpoints de negocio).
- ✅ Sin MediatR (usar `Mediator` MIT según D-01); sin `FluentValidation.AspNetCore` (deprecado); FluentValidation core ni behaviors — FASE 5.
- ✅ Sin repositorios, Unit of Work, configuraciones de entidades ni migraciones — FASE 4.
- ✅ Sin avanzar a la FASE 3: este informe espera aprobación.
- ✅ Todos los comandos reportados son salidas reales (§14–§18).
- ✅ Nada existente fue sobrescrito (§19); servicios existentes no fueron detenidos ni modificados (Docker Desktop apagado, PostgreSQL local sin tocar).
- ✅ Sin secretos reales: `.env.example` sólo con placeholders; `.env` ignorado por git.
- ✅ `docs/fase-1-auditoria-arquitectura.md` no fue modificado.

## 21. Observaciones y pendientes

| # | Observación |
|---|---|
| 1 | El daemon de Docker sigue apagado: la plantilla compose quedó **validada con `docker compose config`**, pero `docker compose up` (build de imagen + Testcontainers en CI local) queda para cuando se necesite — D-14 sigue abierto para la FASE 4 |
| 2 | CI no pudo ejecutarse en GitHub desde aquí (no hay push); los tres comandos del workflow fueron validados localmente con idéntica sintaxis |
| 3 | CORS abierto (`AllowAnyOrigin`) es intencional en el andamiaje: se endurece en FASE 5/6 cuando existan endpoints autenticados |
| 4 | El documento OpenAPI publica `paths: {}` hasta que existan endpoints de negocio (FASE 5+) |
| 5 | Decisiones sin tocar, pendientes de fases posteriores: D-04, D-06…D-14, D-16*(ii)*, D-17, D-18 (§19.6 de la FASE 1) |

## 22. Siguiente paso

**FASE 3 — Dominio:** `Nina.Domain` completo (agregados `Order`/`Payment`/`Refund`, `Client`, `Product`, `User`, snapshots, enums, máquina de estados, reglas de saldo §18, sin dependencias externas) con tests de dominio. **Espera aprobación para iniciar.**

---

*Fin del informe FASE 2.*
