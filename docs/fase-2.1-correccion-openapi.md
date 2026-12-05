# FASE 2.1 — Corrección de exposición del documento OpenAPI

> Informe de corrección puntual sobre la FASE 2 (`docs/fase-2-andamiaje.md`).
> Fecha de ejecución: 2026-12-04. Alcance: sólo la exposición de `/openapi/v1.json` según D-12.

---

## 1. Causa de la corrección

La decisión **D-12** del documento de auditoría (`docs/fase-1-auditoria-arquitectura.md`) establece:

- §12 (línea 645): *"Endpoints públicos únicamente: `POST /api/auth/login`, `GET /health`, y **OpenAPI en desarrollo** (D-12)."*
- §15 (línea 874): *"**D-12** — Swagger/Scalar en producción — opciones: (a) **Solo en Development**; (b) Siempre con auth — **(a) por defecto**."*

En la FASE 2 se interpretó que D-12 restringía sólo la UI gráfica y se publicó `/openapi/v1.json` en **todos** los entornos (registrado en `docs/fase-2-andamiaje.md`, §7). Esa interpretación es **incorrecta**: D-12 se refiere al *documento OpenAPI en producción*, no únicamente a la interfaz. Corrección aplicada en esta FASE 2.1.

## 2. Archivos modificados

| Archivo | Cambio |
|---|---|
| `src/Nina.Api/Program.cs` | `app.MapOpenApi()` movido **dentro** del bloque `if (app.Environment.IsDevelopment())`, junto a `app.UseSwaggerUI(...)` |
| `tests/Nina.IntegrationTests/ApiSmokeTests.cs` | Test `Health_and_openapi_keep_working_in_production` → renombrado y corregido a `Production_allows_health_but_hides_openapi_document`: `/health` → 200 y `/openapi/v1.json` → **404** en Production |
| `README.md` | Sólo la fila de la tabla de endpoints: `/openapi/v1.json` pasó de "Todos los entornos" a **"Solo Development"** (coherencia documental) |

**No se modificaron:** `docs/fase-1-auditoria-arquitectura.md`, `docs/fase-2-andamiaje.md`, ningún `.csproj`, `Directory.*.props`, `global.json`, Docker, CI, configuración ni el resto del pipeline de `Program.cs`. Sin dependencias nuevas (los paquetes siguen siendo los mismos 8 de la FASE 2). Swagger UI se conserva (elección aprobada por el propietario; no se cambió a Scalar).

## 3. Comportamiento final por entorno

| Endpoint | Development | Production |
|---|---|---|
| `GET /health` | 200 `Healthy` | **200 `Healthy`** |
| `GET /openapi/v1.json` | 200 (OpenAPI 3.1.1) | **404** |
| `GET /swagger/index.html` (Swagger UI) | 200 | **404** |

`builder.Services.AddOpenApi()` permanece registrado en todos los entornos (registro de servicios sin efecto visible); lo que se condiciona es el **mapeo** de los endpoints.

## 4. Pruebas ejecutadas y resultados reales

Los tres comandos de la sección 5 del pedido fueron ejecutados tal cual, en orden:

**`dotnet restore Nina.sln`**

```
  Determinando los proyectos que se van a restaurar...
  Todos los proyectos están actualizados para la restauración.
```

**`dotnet build Nina.sln -c Release --no-restore`**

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

Tiempo transcurrido 00:00:05.41
```

**`dotnet test --solution Nina.sln -c Release`**

```
Ejecutando pruebas desde ...\tests\Nina.ArchitectureTests\bin\Release\net10.0\Nina.ArchitectureTests.dll (net10.0|x64)
Ejecutando pruebas desde ...\tests\Nina.UnitTests\bin\Release\net10.0\Nina.UnitTests.dll (net10.0|x64)
Ejecutando pruebas desde ...\tests\Nina.IntegrationTests\bin\Release\net10.0\Nina.IntegrationTests.dll (net10.0|x64)
...Nina.UnitTests.dll (net10.0|x64) correcto (777ms)
...Nina.ArchitectureTests.dll (net10.0|x64) correcto (820ms)
...Nina.IntegrationTests.dll (net10.0|x64) correcto (1s 576ms)

Resumen de la serie de pruebas: Correcta!
  total: 19
  error: 0
  correcto: 19
  omitido: 0
  duración: 2s 069ms
```

**19/19 en verde**, build limpio.

### Matriz de verificación por prueba (códigos HTTP reales vía `WebApplicationFactory`)

| Entorno | Endpoint | Esperado | Prueba |
|---|---|---|---|
| Development | `/health` | 200 | `Health_endpoint_returns_healthy_in_development` ✅ |
| Development | `/openapi/v1.json` | 200 (+ JSON OpenAPI 3.x válido) | `Openapi_document_is_served_in_development` ✅ |
| Development | `/swagger/index.html` | 200 (+ `swagger-ui`) | `Swagger_ui_is_available_in_development` ✅ |
| Production | `/health` | 200 | `Production_allows_health_but_hides_openapi_document` ✅ |
| Production | `/openapi/v1.json` | **404** | `Production_allows_health_but_hides_openapi_document` ✅ |
| Production | `/swagger/index.html` | 404 | `Swagger_ui_is_not_available_in_production` ✅ |

## 5. Confirmación de que D-12 queda respetada

✅ **D-12 respetada en su opción (a):** ni el documento OpenAPI ni la UI Swagger están disponibles en Production (ambos 404); `/health` sigue siendo el único endpoint operativo en producción junto con los futuros endpoints de negocio protegidos. Esto coincide textualmente con §12 y §15 de la FASE 1.

## 6. Confirmación de que no se modificó el resto del andamiaje

- ✅ `docs/fase-1-auditoria-arquitectura.md` — intacto.
- ✅ `docs/fase-2-andamiaje.md` — intacto (la fila §7 que documentaba el comportamiento anterior queda histórica; este informe la corrige).
- ✅ Solución, 7 proyectos, paquetes, versiones, `global.json`, CPM, `.editorconfig`, `.gitignore`, `Dockerfile`, `docker-compose.yml`, `.env.example`, CI — sin cambios.
- ✅ Sin dependencias agregadas ni eliminadas; sin entidades, repositorios, migraciones ni endpoints funcionales.
- ✅ Sin lógica de negocio; **no se inició la FASE 3**.
- ✅ Sin commits; servicios locales y configuración de Docker no fueron tocados.

---

*Fin del informe FASE 2.1. Esperando revisión.*
