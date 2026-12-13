# Parche de seguridad — `System.Text.Json` / NU1903

> **Repositorio:** `nina-orders-api`
> **Fecha:** 2026-12-12
> **Tipo:** Corrección puntual de seguridad (dependencia transitiva)
> **Estado:** Cambio aplicado, verificado y documentado. **Espera revisión y autorización explícita.**
> **Restricciones cumplidas:** no se inició FASE 5 ni ninguna otra fase; no se crearon commits; no se modificó lógica de negocio, handlers, DTOs, entidades ni pruebas funcionales; no se deshabilitó NU1903 ni se agregaron supresiones; TFM (`net10.0`) y `global.json` intactos.

---

## 1. Diagnóstico y origen de la vulnerabilidad

### 1.1 Avisos detectados (antes del parche)

`dotnet restore` / `dotnet build` emitían **4 advertencias NU1903** (2 avisos × 2 proyectos):

| Proyecto | Aviso |
|---|---|
| `Nina.Api` | `System.Text.Json` 11.0.0 — [GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg) |
| `Nina.Api` | `System.Text.Json` 11.0.0 — [GHSA-mr7c-36pq-2g89](https://github.com/advisories/GHSA-mr7c-36pq-2g89) |
| `Nina.IntegrationTests` | `System.Text.Json` 11.0.0 — GHSA-jhxf-6qff-p2jg |
| `Nina.IntegrationTests` | `System.Text.Json` 11.0.0 — GHSA-mr7c-36pq-2g89 |

### 1.2 Advisories (verificados en GitHub Advisory Database, dic-2026)

| Advisory | CVE | Severidad | Efecto | Paquetes afectados | Versiones corregidas |
|---|---|---|---|---|---|
| GHSA-jhxf-6qff-p2jg | CVE-2026-128145 | **Alta 7.5** (CWE-407, DoS por CPU) | JSON/CBOR manipulado consume CPU excesiva | `System.Text.Json` **>=10.0.0 <=10.0.15** y **=11.0.0**; también `Microsoft.Bcl.Cryptography`, `System.Formats.Cbor` y `Microsoft.NETCore.App.Runtime.*` | **10.0.16** / **11.0.1** |
| GHSA-mr7c-36pq-2g89 | CVE-2026-136570 | **Alta 7.5** (CWE-770, memoria sin límite) | Caché sin límite de nombres de propiedad JSON agota memoria | `System.Text.Json` **>=10.0.0 <=10.0.15** y **=11.0.0**; runtime packs | **10.0.16** / **11.0.1** |

Publicados ambos el **8 de diciembre de 2026** (servicing .NET 10.0.16 / .NET 11.0.1).

### 1.3 Origen en el árbol de dependencias

El paquete **no** es referencia directa de ningún proyecto: llega por la cadena de **Serilog** (verificado en `project.assets.json`, sección `targets/net10.0`):

```
Serilog.AspNetCore 11.0.1              (directo en Nina.Api)
└─ Serilog.Settings.Configuration 11.0.1
   └─ Microsoft.Extensions.DependencyModel 11.0.0
      └─ System.Text.Json [11.0.0, )   → resuelto 11.0.0  ← VULNERABLE
```

- **`Nina.Api`**: lo recibe directamente de la cadena anterior.
- **`Nina.IntegrationTests`**: lo hereda vía `ProjectReference` a `Nina.Api` (mismo grafo).
- **`Nina.UnitTests`, `Nina.ArchitectureTests`, `Nina.Domain`, `Nina.Application`, `Nina.Infrastructure`**: **no** contienen `System.Text.Json` (verificado uno por uno) → sin avisos.

### 1.4 Otras dependencias de los advisories

- `Microsoft.Bcl.Cryptography` y `System.Formats.Cbor` (afectados por GHSA-jhxf): **no están en el grafo** de ningún proyecto (verificado en los 7 `project.assets.json`).
- `System.IO.Pipelines 11.0.0` y `System.Text.Encodings.Web 11.0.0` (en el grafo): **no** figuran en ninguno de los dos advisories → no requerían corrección propia.

---

## 2. Árbol de dependencias relevante — antes y después

### Antes

```
Nina.Api / Nina.IntegrationTests [net10.0]
  Serilog.AspNetCore 11.0.1 (directo)
    └─ Serilog.Settings.Configuration 11.0.1
        └─ Microsoft.Extensions.DependencyModel 11.0.0
            └─ System.Text.Json 11.0.0          ← NU1903 (×2 advisories)
                 ├─ System.IO.Pipelines 11.0.0
                 └─ System.Text.Encodings.Web 11.0.0
```

### Después

```
Nina.Api / Nina.IntegrationTests [net10.0]
  Serilog.AspNetCore 11.0.1 (directo — SIN CAMBIOS)
    └─ Serilog.Settings.Configuration 11.0.1
        └─ Microsoft.Extensions.DependencyModel 11.0.0   (requiere STJ >= 11.0.0)
            └─ System.Text.Json 11.0.1                   ← FIJADO por CPM (pin transitivo)
                 ├─ System.IO.Pipelines 11.0.1           ← upgrade automático (requerido por STJ 11.0.1)
                 └─ System.Text.Encodings.Web 11.0.1     ← upgrade automático (requerido por STJ 11.0.1)
```

Confirmado en `dotnet list package --include-transitive`:

| Proyecto | Paquete | Resuelto antes | Resuelto después |
|---|---|---|---|
| `Nina.Api` | `System.Text.Json` | 11.0.0 | **11.0.1** |
| `Nina.Api` | `System.IO.Pipelines` | 11.0.0 | 11.0.1 (derivado) |
| `Nina.Api` | `System.Text.Encodings.Web` | 11.0.0 | 11.0.1 (derivado) |
| `Nina.IntegrationTests` | `System.Text.Json` | 11.0.0 | **11.0.1** |
| `Nina.IntegrationTests` | `System.IO.Pipelines` / `System.Text.Encodings.Web` | 11.0.0 | 11.0.1 (derivado) |

**Todos los demás paquetes permanecen en idénticas versiones** (Serilog 11.0.1, Swashbuckle 11.0.1, Microsoft.AspNetCore.* 10.0.15, Mediator 3.0.2, Shouldly 4.3.0, xunit.v3 4.0.4, etc.).

---

## 3. Archivos modificados

**Único archivo modificado por este parche:** `Directory.Packages.props` (+2 líneas):

```xml
<PropertyGroup>
  <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  <CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>   <!-- nuevo -->
</PropertyGroup>
...
  <PackageVersion Include="System.Text.Json" Version="11.0.1" />                          <!-- nuevo -->
```

- **No** se modificó ningún `.csproj`, `global.json`, `Directory.Build.props`, `nuget.config` (no existe), código, pruebas ni informes anteriores.
- `git status` confirma que el resto de archivos modificados/no rastreados del working tree son **preexistentes** de las fases 3.1/4/4.1/4.2 aún sin commitear; este parche no los tocó.

---

## 4. Versión elegida y justificación de compatibilidad

### Elegida: `System.Text.Json 11.0.1`

**¿Por qué 11.0.1 y no 10.0.16?**

1. **El árbol real exige la rama 11.x:** `Microsoft.Extensions.DependencyModel 11.0.0` declara `System.Text.Json [11.0.0, )`. Fijar **10.0.16** quedaría **por debajo del mínimo requerido** → **downgrade → advertencia NU1605**, que las instrucciones prohíben expresamente. La rama 10.0.16 solo sería la correcta si el grafo exigiera `System.Text.Json` en el rango 10.x (no es el caso).
2. **11.0.1 es la versión corregida de la rama 11.x** para ambos advisories (rango afectado `= 11.0.0` → parcheado `11.0.1`) y **satisface** `[11.0.0, )` → upgrade dentro del rango permitido, sin NU1605.

**¿Es compatible con `net10.0`?** Sí, verificado de dos formas:

- El nupkg de `11.0.1` (descargado de nuget.org) contiene **`lib/net10.0/System.Text.Json.dll`** además de `lib/net11.0`, `lib/net462` y `lib/netstandard2.0`.
- Su grupo de dependencias para **`net10.0`** está declarado oficialmente en NuGet (`System.IO.Pipelines [11.0.1,)`, `System.Text.Encodings.Web [11.0.1,)`).

Es decir: la rama 11.x de `System.Text.Json` **publica assets para .NET 10** (el paquete de plataforma sigue siendo multi-TFM), por lo que fijar 11.0.1 en un proyecto `net10.0` es soporte oficial, no un atajo.

**¿Por qué transitive pinning (CPM)?**

- Un `PackageVersion` de CPM clásico **solo** aplica a `PackageReference` **directos**; `System.Text.Json` es transitivo. Para fijarlo "mediante Central Package Management en `Directory.Packages.props`" (como pide el encargo) se habilitó **`CentralPackageTransitivePinningEnabled`** (NuGet ≥ 6.2; SDK 10.0.404 lo soporta).
- Alternativa descartada: agregar `PackageReference` en `Nina.Api.csproj` **y** `Nina.IntegrationTests.csproj` = referencias duplicadas en múltiples proyectos (lo que la restricción 3 pide evitar).

**Efectos verificados del pin:**

- `System.IO.Pipelines` y `System.Text.Encodings.Web` suben 11.0.0 → 11.0.1 porque el propio `System.Text.Json 11.0.1` los requiere con `[11.0.1,)`: son **upgrades automáticos de las dependencias del paquete pineado**, no actualizaciones de paquetes ajenas, y ninguno de los dos está en los advisories.
- No se agregó **ningún paquete nuevo** (`System.Text.Json` ya estaba en el grafo); no se actualizó Serilog ni ningún otro paquete por decisión propia.
- El flag hace que **toda** entrada `PackageVersion` sea también pin transitivo; para las entradas existentes esto es **sin efecto** (ya resuelven exactamente a esas versiones — verificado, cero cambios en el resto del grafo).

---

## 5. Resultados de restore, build y tests

Ejecutados en PowerShell 5.1 desde la raíz, con los comandos exactos pedidos:

**`dotnet restore`** (y re-ejecutado con `--force` para forzar la auditoría completa):

```
Determinando los proyectos que se van a restaurar...
Todos los proyectos están actualizados para la restauración.
```

→ **Sin advertencias** (antes: 4× NU1903). Con `--force`: salida sin `NU19xx`, `NU16xx`, avisos ni errores.

**`dotnet build Nina.sln -c Release`**

```
Compilación correcta.
    0 Advertencia(s)
    0 Errores

Tiempo transcurrido 00:00:10.10
```

**`dotnet test Nina.sln -c Release`**

```
  total: 289
  error: 0
  correcto: 289
  omitido: 0
```

**`dotnet list package --include-transitive`**

- Sin avisos de restauración.
- `System.Text.Json` → **Resuelto 11.0.1** en `Nina.Api` e `Nina.IntegrationTests`.
- Resto de paquetes: versiones idénticas al estado previo (§2).
- Sin `NU1605`, sin conflictos de versiones, sin paquetes duplicados.

---

## 6. Estado de NU1903 y otras advertencias

| Verificación | Antes | Después |
|---|---|---|
| NU1903 (`System.Text.Json`) | **4** | **0** ✅ |
| NU1605 (downgrades) | 0 | **0** ✅ |
| Otros avisos de build (CS/NU) | 0 | **0** ✅ |
| Errores de build | 0 | **0** ✅ |
| Tests | 289/289 | **289/289** ✅ |

**Nada se ocultó:** no se agregó `NoWarn`, no se deshabilitó `NuGetAudit`, no se crearon `NuGetAuditSuppress`/supresiones, no se editó ningún archivo de configuración de auditoría. La desaparición del aviso es porque la versión resuelta ya no cae en el rango afectado (auditada en cada `restore`).

---

## 7. Diagnóstico de SDK, runtime, Docker y CI

*Diagnóstico solamente — no se actualizó nada (§6 de las instrucciones).*

### 7.1 SDK y runtime local

| Componente | Versión instalada | Versión corregida | Estado |
|---|---|---|---|
| SDK .NET | **10.0.404** (además 8.0.404) | — | `global.json` pide `10.0.100` + `rollForward: latestFeature` → **compatible, sin cambios** |
| Runtime `Microsoft.NETCore.App` | **10.0.15** | **10.0.16** | ⚠️ **Afectado** por ambos CVEs (rango 10.0.0–10.0.15) — **no actualizado** (requiere autorización) |
| Runtime `Microsoft.AspNetCore.App` | **10.0.15** | **10.0.16** | ⚠️ Ídem |
| Runtime `Microsoft.WindowsDesktop.App` | 10.0.15 | 10.0.16 | Ídem (no usado por la API) |

Notas:

- El aviso del SDK actualiza el compilador, **no** el runtime compartido: aun con SDK 10.0.404, el runtime sigue en 10.0.15.
- **Mitigación parcial del parche:** la app es *framework-dependent* y ahora tiene `System.Text.Json 11.0.1` **app-local** (los ensamblados del directorio de la aplicación tienen precedencia sobre el framework compartido), por lo que el código de la API ejecuta la versión corregida. **No sustituye** actualizar el runtime: el framework compartido 10.0.15 sigue afectado para cualquier componente que cargue de él.
- La app no usa `System.Formats.Cbor` ni `Microsoft.Bcl.Cryptography` (los otros paquetes afectados por GHSA-jhxf) → sin exposición por esa vía.

### 7.2 Docker

| Artefacto | Estado | Observación |
|---|---|---|
| `Dockerfile` — build | `mcr.microsoft.com/dotnet/sdk:10.0` (tag flotante) | Se actualizará solo en el próximo build con `--pull` cuando el tag apunte a 10.0.16 |
| `Dockerfile` — runtime | `mcr.microsoft.com/dotnet/aspnet:10.0` (tag flotante) | **Es el que determina la exposición en despliegue** (app framework-dependent). Imagen local cacheada puede seguir siendo 10.0.15 |
| `docker-compose.yml` | `api` (build desde Dockerfile) + `postgres:16-alpine` | Postgres no relacionado con los advisories |

**No se modificó** el Dockerfile ni el compose. Acción pendiente: rebuild con `dotnet build --pull` / `docker compose build --pull` tras la autorización.

### 7.3 CI (`.github/workflows/ci.yml`)

- `actions/setup-dotnet@v4` con `dotnet-version: **10.0.x**` → **flotante**: los runners hospedados de GitHub instalarán el último SDK/runtime 10.0.x disponible (incluye 10.0.16 cuando esté publicado en el canal). **No** está pineado a 10.0.15.
- Pipeline: `dotnet restore` → `dotnet build -c Release --no-restore` → `dotnet test --no-build`. Con el parche, la auditoría NU1903 quedará limpia también en CI.
- **No se modificó** el pipeline. Acción recomendada (pendiente de autorización): tras confirmar disponibilidad, verificar la versión instalada por el runner o pinear explícitamente `10.0.16`.

---

## 8. Riesgos y tareas pendientes

| # | Pendiente | Requiere |
|---|---|---|
| 1 | **Actualizar el runtime local 10.0.15 → 10.0.16** (instalador .NET / `dotnet-install`) para cerrar los CVE a nivel de framework compartido | Autorización explícita |
| 2 | **Rebuild de imágenes Docker con `--pull`** (`sdk:10.0` y `aspnet:10.0`) para que el despliegue corra sobre 10.0.16 | Autorización explícita |
| 3 | **CI:** confirmar que el runner instale runtime ≥10.0.16 (o pinear la versión) | Autorización explícita |
| 4 | **Observación preexistente (fuera de alcance):** `Microsoft.Extensions.* 11.0.0` llegan transitivamente a proyectos `net10.0` vía `Serilog.AspNetCore 11.0.1`. **No** están en los advisories de diciembre y el build/tests quedan verdes; si se desea, evaluar en una fase futura (p. ej. alineación de Serilog con la línea .NET 10) | Decisión futura |
| 5 | **Efecto del `CentralPackageTransitivePinningEnabled`:** cualquier `PackageVersion` futuro pasa a ser también pin transitivo; si otro camino requiriera una versión superior, NuGet emitiría NU1605 (comportamiento deseado de control central, a saber) | A tener en cuenta |
| 6 | **Commits pendientes** de las fases 3.1/4/4.1/4.2 y de este parche (no se pidió ninguno) | Autorización explícita |

---

## 9. Confirmación expresa

- ✅ **No se inició la FASE 5** ni ninguna otra fase.
- ✅ **No se crearon commits** (`git log` sin cambios: el último sigue siendo `2826e3e`; este parche no tocó Git).
- ✅ **No se modificó** `Nina.Domain`, `Nina.Application`, `Nina.Infrastructure` ni `Nina.Api` (el único cambio de este parche es `Directory.Packages.props`).
- ✅ **No se modificó** lógica de negocio, handlers, DTOs, entidades ni pruebas funcionales (los 289 tests corren intactos sobre el mismo código).
- ✅ **No se agregaron** paquetes nuevos; **no se actualizaron** dependencias ajenas a esta vulnerabilidad; **no se cambió** el TFM ni `global.json`; **no se deshabilitó** NU1903 ni se crearon supresiones.
- ✅ **No se sobrescribieron** informes de fases anteriores.

**Verificación final:** restore limpio · build **0 advertencias / 0 errores** · tests **289/289** · NU1903 **0** · NU1605 **0**.

**Me detengo aquí.** Quedo a la espera de su revisión y autorización; no avancé a ninguna otra fase.
