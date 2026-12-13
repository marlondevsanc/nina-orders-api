# Actualización de seguridad — Runtime .NET 10, Docker y CI

> **Repositorio:** `nina-orders-api`
> **Fecha:** 2026-12-12
> **Tipo:** Intervención de seguridad operativa (post-parche `System.Text.Json 11.0.1`, aprobado)
> **Estado:** Local y Docker verificados; CI modificado y validado localmente (sin ejecución real). **Espera revisión y autorización explícita.**
> **Alcance de cambios de código:** `.github/workflows/ci.yml` + archivo nuevo `.dockerignore` + este informe. **Nada más.**
> **Diferenciación explícita:** §4–§5 = **reconstrucción local** (no es despliegue); §6 = **validación local del YAML** (no es ejecución de GitHub Actions); **no se publicó ninguna imagen ni se realizó ningún despliegue.**

---

## 1. Estado inicial y final del SDK

| | Inicial | Final |
|---|---|---|
| SDK seleccionado por `global.json` | **10.0.404** (`dotnet --info`) | **10.0.405** (`dotnet --info`) |
| SDKs instalados | `8.0.404`, `10.0.404` | `8.0.404` *(intacto)*, `10.0.404` *(conservado)*, **`10.0.405`** *(nuevo)* |
| Host `dotnet` | 10.0.15 | **10.0.16** |
| `global.json` | `sdk 10.0.100`, `rollForward: latestFeature` | **Sin modificar** — resuelve correctamente a 10.0.405 (verificado: la CLI informa "Versión del SDK: 10.0.405") |

- **No se eliminó** el SDK `8.0.404` (prohibido) ni ninguna otra versión.
- **No se modificó `global.json`**: la configuración existente (`10.0.100` + `latestFeature`) sigue siendo compatible y ahora selecciona 10.0.405 — no hubo justificación para tocarlo.

## 2. Estado inicial y final de ambos runtimes

| Runtime | Inicial | Final |
|---|---|---|
| `Microsoft.NETCore.App` | **10.0.15** (⚠️ afectado por CVE-2026-128145 / CVE-2026-136570) | **10.0.16** ✅ *(además permanece 10.0.15 lateral y 8.0.11 intacto)* |
| `Microsoft.AspNetCore.App` | **10.0.15** (⚠️ ídem) | **10.0.16** ✅ *(además permanece 10.0.15 lateral y 8.0.11 intacto)* |
| `Microsoft.WindowsDesktop.App` (colateral) | 10.0.15 | 10.0.16 *(no usado por la API)* |

Notas:

- Los runtimes `10.0.15` **no fueron desinstalados** (no estaba pedido; el instalador los conserva lateralmente). Nina no los usa: las apps *framework-dependent* sin pin de runtime hacen roll-forward al parche más alto instalado → **10.0.16** (verificado: host `10.0.16` y las 289 pruebas corriendo sobre él).
- **Confirmación explícita pedida:** los runtimes de .NET 10 utilizados por Nina son **10.0.16** (≥10.0.16) — local (`dotnet --list-runtimes`) **y** en contenedor (§5).

## 3. Método utilizado para la actualización local

1. **Diagnóstico (FASE A):** `dotnet --info`, `--list-sdks`, `--list-runtimes` (estado inicial de §1–§2); inspección de `global.json`, `Dockerfile`, `docker-compose.yml`, `.github/workflows/ci.yml`; `winget list` reveló que **el SDK fue instalado originalmente con winget** (`Microsoft.DotNet.SDK.10 10.0.404`, con `10.0.405` disponible) → se usó ese mismo mecanismo. Docker Desktop estaba instalado pero **el daemon no corría**.
2. **Actualización (FASE B):**

   ```
   winget upgrade --id Microsoft.DotNet.SDK.10 --exact --accept-source-agreements --accept-package-agreements --silent
   → Descargando dotnet-sdk-10.0.405-win-x64.exe
   → El hash del instalador se verificó correctamente
   → Instalado correctamente
   ```

   El paquete winget del SDK instala el SDK y los runtimes empaquetados con él (10.0.16) en `C:\Program Files\dotnet`.
3. **Verificación posterior a la operación (no se asumió nada):** `dotnet --info` / `--list-sdks` / `--list-runtimes` re-ejecutados → resultados de §1–§2. La actualización del SDK **sí** trajo los runtimes 10.0.16 en este caso, pero se comprobó por separado como exige el procedimiento.
4. Shell **no elevada**: winget elevó el instalador vía UAC (autorización del SO gestionada por el propio sistema); no se ejecutó ningún otro instalador con privilegios.

## 4. Resultado de la reconstrucción Docker

1. **Daemon:** `docker version` falló inicialmente (daemon caído) → se lanzó Docker Desktop → daemon disponible (`server 29.9.2`). Cliente: 29.9.2, contexto `desktop-linux`.
2. **Imágenes base (`docker pull`):** ambas actualizadas —
   - `mcr.microsoft.com/dotnet/sdk:10.0` → digest `sha256:aff8e563…` (creada hace 5 días) → **SDK 10.0.405 + runtimes 10.0.16** (verificado con `docker run --rm … dotnet --list-sdks/--list-runtimes`).
   - `mcr.microsoft.com/dotnet/aspnet:10.0` → digest `sha256:e4f02c02…` → **runtimes 10.0.16** (verificado ídem).
   - **El `Dockerfile` NO se modificó:** los tags flotantes ya resuelven a imágenes corregidas (10.0.16 / SDK 10.0.405), como exige el procedimiento.
3. **Primer `docker compose build --pull`: FALLÓ** con `NETSDK1064: Package Microsoft.AspNetCore.OpenApi, version 10.0.15 was not found` en `dotnet publish --no-restore`.
   - **Causa raíz (preexistente, ajena a esta actualización):** el repositorio **no tenía `.dockerignore`**; el `Dockerfile` ejecuta `RUN dotnet restore` y **después** `COPY src/ src/`, lo que **sobrescribe** el `obj/` del contenedor con el `obj/` del host, cuyo `project.assets.json` apunta a `C:\Users\NITRO 5\.nuget\packages\` (rutas Windows) → el publish en Linux no encuentra ningún paquete.
   - **Prueba empírica:** una imagen sonda con `COPY src/ src/` mostró que `src/Nina.Api/obj/project.assets.json` **sí** entra en el contexto de build (sin `.dockerignore`, nada lo excluye). Este fallo ocurre en cualquier máquina que haya hecho un `dotnet build` local antes de construir la imagen — no fue introducido por el parche de seguridad ni por esta intervención.
4. **Corrección mínima aplicada y justificada (archivo nuevo `.dockerignore`):**

   ```
   **/bin/
   **/obj/
   .git/
   TestResults/
   ```

   Justificación: es el estándar para este defecto clásico; **no toca el `Dockerfile`, sus versiones, el código, los paquetes ni la arquitectura**; excluye solo artefactos de build/host que el `Dockerfile` jamás necesita (él copia `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `src/**/*.csproj` y `src/`). Sin esto, **la reconstrucción no puede completarse** y la verificación del contenedor sería imposible. *Queda sujeta a su ratificación.*
5. **Reconstrucción exitosa:** `docker compose build --pull` → `Image nina-orders-api-api Built` (exit 0; contexto bajó de 31 kB a 13 kB con el `.dockerignore` activo).
6. **Servicio iniciado:** `docker compose up -d` → `nina-postgres (healthy)` + `nina-api (Up)`; logs: *"Now listening on: http://[::]:8080 … Application started"*; una petición HTTP al host responde (404 en `/swagger/index.html` — el servidor contesta, el enrutado de esa ruta no es alcance de esta intervención).
7. **Esto es una reconstrucción LOCAL**, no un despliegue: la imagen existe solo en este Docker Desktop; **no se publicó en ningún registro externo**.

## 5. Versiones verificadas dentro del contenedor

```
$ docker compose exec api dotnet --list-runtimes
Microsoft.AspNetCore.App 10.0.16 [/usr/share/dotnet/shared/Microsoft.AspNetCore.App]
Microsoft.NETCore.App 10.0.16 [/usr/share/dotnet/shared/Microsoft.NETCore.App]
```

✅ **Ambos runtimes en 10.0.16 (≥10.0.16)** dentro del contenedor `nina-api`, construido sobre `aspnet:10.0` y ejecutando la API.

## 6. Cambios realizados en CI

**Qué instala realmente el runner (determinado, no ejecutado):** `actions/setup-dotnet@v4` con `dotnet-version: 10.0.x` resuelve en tiempo de ejecución al **último SDK de la banda 10.0 publicado en el canal** — hoy `10.0.405`, que empaqueta los runtimes `10.0.16`. La instalación flotante se mantiene (objetivo 4: no pinear una versión que quede obsoleta). *Esto es inferencia documentada de la semántica de `setup-dotnet` + disponibilidad del canal; el pipeline real no se ejecutó (§10).*

**Cambio único: un paso nuevo insertado entre `Setup .NET` y `Restore` — "Verify .NET security versions"**, con justificación por parte:

| Parte del cambio | Justificación (objetivos) |
|---|---|
| `dotnet --info` + `dotnet --list-runtimes` al inicio del paso | Objetivo 2: **verificación explícita e visible** de SDK y runtimes en el log de cada ejecución |
| Piso de seguridad `required="10.0.16"` aplicado a `Microsoft.NETCore.App` y `Microsoft.AspNetCore.App` (toma el 10.x **más alto** instalado, que es el que usa la app por roll-forward) | Objetivo 3: **el pipeline falla con `::error::` y `exit 1`** si el runtime 10.x fuera `< 10.0.16` — no continúa en silencio |
| `dotnet-version: 10.0.x` **sin cambios** | Objetivo 4: mantiene el último servicing de .NET 10 sin fijar versión |
| `Restore` / `Build` / `Test` **intactos**, misma estructura funcional | Objetivo 5 |

**Validación local (≠ ejecución real):**

- `actionlint` (contenedor local) sobre el workflow → **exit 0, sin errores** de sintaxis ni de shellcheck.
- El script del guardio se ejecutó **dentro de `mcr.microsoft.com/dotnet/sdk:10.0`** en ambos caminos:
  - piso `10.0.16` (caso real): `Microsoft.NETCore.App 10.0.16 >= 10.0.16 OK` / `Microsoft.AspNetCore.App 10.0.16 >= 10.0.16 OK` → **exit 0**;
  - piso `10.0.17` (simulación de regresión): `::error::… is below the security floor …` → **exit 1** (el pipeline se detendría).
- **No se ejecutó el workflow en GitHub Actions** (no hay acceso y está prohibido crear commits/push): esto es **validación local del YAML**, no una corrida real. La primera ejecución real en GitHub confirmará el log de versiones; el guardio garantiza que falle si algo baja de 10.0.16.

## 7. Resultado de restore, build y tests (regresión de Nina)

| Comando | Resultado |
|---||---|
| `dotnet restore` | Restaura los 7 proyectos — **0 avisos NU19xx/NU16xx, 0 errores** |
| `dotnet build Nina.sln -c Release` | **0 Advertencia(s), 0 Errores** |
| `dotnet test Nina.sln -c Release` | **total 289 · error 0 · correcto 289 · omitido 0** |
| `dotnet list package --include-transitive` | **Sin avisos NU19xx/NU16xx**; `System.Text.Json` = **11.0.1** en `Nina.Api` e `Nina.IntegrationTests` (parche anterior intacto) |

## 8. Estado final de NU1903 y otras advertencias

- **NU1903: 0** (en restore, build y list package).
- **NU1605: 0** (sin downgrades).
- **Otros avisos de build: 0.**
- **Ningún paquete nuevo ni actualizado** en esta intervención: el grafo es idéntico al del parche aprobado (`System.Text.Json 11.0.1`, resto de versiones sin cambios). Este toque fue **solo de entorno** (SDK/runtime/Docker/CI), no de dependencias.

## 9. Archivos modificados

| Archivo | Cambio |
|---|---|
| `.github/workflows/ci.yml` | **Modificado:** +1 paso `Verify .NET security versions` (§6); resto intacto |
| `.dockerignore` | **Nuevo** (4 líneas): corrección mínima del bloqueo de build preexistente (§4.4) |
| `docs/actualizacion-runtime-dotnet10-seguridad.md` | **Nuevo** (este informe) |

**No se modificó:** `Dockerfile`, `docker-compose.yml`, `global.json`, `Directory.Packages.props`, `Directory.Build.props`, ningún `.csproj`, ninguna fuente de `Nina.*`, ninguna prueba, ningún informe anterior. (`git status` muestra además modificaciones/no rastreados **preexistentes** de las fases 3.1/4/4.1/4.2 y del parche `System.Text.Json` ya aprobado — no tocados en esta intervención.)

## 10. Acciones pendientes por limitaciones de acceso o infraestructura

| # | Pendiente | Motivo |
|---|---|---|
| 1 | **Ejecutar el pipeline real en GitHub Actions** para confirmar en los logs qué SDK/runtime instala el runner y que el guardio pase | Requiere commit + push — **prohibidos** en esta intervención. Distinción clara: solo se validó el YAML localmente (§6) |
| 2 | **Despliegue / publicación de la imagen** en registro externo y actualización de entornos productivos | **Prohibido** (no se realizó; la imagen solo existe en este Docker Desktop) |
| 3 | **Rebuild de imágenes en los entornos de despliegue** con `--pull` cuando esos entornos construyan (sus Dockerfiles ya apuntan a tags flotantes corregidos) | Fuera de este máquina/alcance |
| 4 | Dejar explícito si se desea **detener los contenedores locales** (`docker compose down`) — hoy quedaron **corriendo** (`nina-api` Up, `nina-postgres` healthy) por verificación | No estaba pedido detenerlos; se deja estado documentado |
| 5 | Los runtimes **10.0.15** y el SDK **10.0.404** permanecen instalados lateralmente (no usados por Nina). No se pidió retirarlos | Opcional, requiere autorización |
| 6 | Ratificar el **`.dockerignore`** (§4.4) — sin él la imagen no se puede construir en ninguna máquina con `obj/` local | Corrección fuera de la lista literal de versiones, justificada arriba |

## 11. Confirmación expresa

- ✅ **No se inició la FASE 5** ni ninguna otra fase.
- ✅ **No se crearon commits** (sin `git commit`, sin `git push`; `git log` sin cambios).
- ✅ **No se modificó lógica de negocio, entidades, handlers, DTOs ni pruebas funcionales** (los 289 tests pasan intactos).
- ✅ **No se actualizaron paquetes NuGet** fuera del alcance ni se tocaron decisiones arquitectónicas.
- ✅ **`global.json` sin alterar** (demostrado compatible en §1); **SDK 8.0.404 no eliminado**.
- ✅ **No se realizaron despliegues ni se publicaron imágenes Docker** en registros externos.
- ✅ **No se sobrescribieron informes anteriores.**

**Estado final verificado:** local → SDK **10.0.405**, runtimes **10.0.16** · Docker → imagen reconstruida y contenedor con **10.0.16** (API corriendo) · CI → guardio de piso **10.0.16** añadido y validado localmente · regresión → **build 0/0, 289/289 tests, NU1903 0, NU1605 0, `System.Text.Json 11.0.1`**.

**Me detengo aquí.** Quedo a la espera de su revisión y autorización explícita; no avancé a ninguna otra fase.
