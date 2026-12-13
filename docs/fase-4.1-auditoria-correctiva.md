# FASE 4.1 — Auditoría correctiva de Application

> **Repositorio:** `nina-orders-api`
> **Fecha:** 2026-12-12
> **Estado:** Auditoría completada, correcciones aplicadas, suite en verde. **Espera revisión y autorización explícita.**
> **Fuentes de verdad:** `docs/fase-1-auditoria-arquitectura.md` (revisión 1.3), `docs/fase-3-dominio.md`, `docs/fase-3.1-correcciones-dominio.md`, `docs/fase-4-application-cqrs.md` (los cuatro leídos íntegramente).
> **`AGENTS.md`:** comprobado antes de empezar — **no existe** en el repositorio (ni raíz ni subcarpetas), igual que en FASE 3/3.1.
> **Alcance de cambios:** `src/Nina.Application/**`, `tests/Nina.UnitTests/Application/**`, dos correcciones puntuales en `docs/fase-4-application-cqrs.md` y este documento. **No** se tocó `Nina.Domain`, `Nina.Infrastructure`, `Nina.Api`, `Directory.Packages.props`, paquetes, EF, endpoints, JWT ni FASE 5.
> **`docs/fase-4-application-cqrs.md` no se sobrescribió:** solo se corrigieron dos frases falsas (§3 de este informe), conservando todo el resto.

---

## 1. Hallazgos

| # | Hallazgo | Severidad | Estado |
|---|---|---|---|
| **H1** | **D-17 no estaba implementada:** `VoidPaymentHandler` y `RegisterRefundHandler` no exigían rol `Admin` (ni siquiera autenticación). `ICurrentUser` solo exponía `UserId`, insuficiente para autorizar. | **Alta** (seguridad) | ✅ **Corregido** (§4) |
| **H2** | **El informe FASE 4 describía una prueba "stock insuficiente" que no existe** en `OrderUseCaseTests` ni en ningún archivo; tampoco existe ninguna regla de stock. | Media (informe) | ✅ **Corregido** (§3, §5) |
| **H3** | **Terminología errónea de "stock" en Application:** `ISalesQueries.GetStockTotalsAsync` / `StockTotalsRow` nombraban "stock" a los **saldos financieros** (pendiente de cobrar + excedente). Nina excluye inventario/stock por diseño (FASE 1 §3). | Media (claridad/riesgo de concepto) | ✅ **Corregido — renombrado** (§5) |
| **H4** | **El informe FASE 4 afirmaba que `Nina.Infrastructure` "no existe aún": es falso.** El proyecto existe desde la FASE 2 (esqueleto sin código). | Media (informe) | ✅ **Corregido en el informe y documentado** (§6) |
| **H5** | **Desglose de pruebas incorrecto en el informe FASE 4:** el total (69) era correcto pero la suma por archivo daba 64 (Clients 7→8, Products 6→7, Orders 13→15, Payments 15→16). | Baja (informe) | ✅ **Corregido** (§3) |
| **H6** | **Coherencia de operaciones financieras:** verificada punto por punto — **sin hallazgos**; no se tocó ninguna regla aprobada (§5 de este informe + verificación en §3). | — | ✅ Conforme |
| **H7** | **NU1903 `System.Text.Json` 11.0.0** (2 avisos de seguridad Altos) — dependencia transitiva de `Serilog.AspNetCore`. | Media (seguridad) | ⏳ **Recomendación sin aplicar** (§7, requiere autorización) |

---

## 2. Archivos inspeccionados

**Documentación (leída íntegramente):**

- `AGENTS.md` → comprobado: **no existe**.
- `docs/fase-1-auditoria-arquitectura.md` (§3 alcance/exclusiones, §5 reglas, §11.1 roles, §12 endpoints/roles, §15 decisiones D-03/D-04/D-16/D-17, §18 consistencia financiera, §19 concurrencia).
- `docs/fase-3-dominio.md`, `docs/fase-3.1-correcciones-dominio.md`, `docs/fase-4-application-cqrs.md`.

**Solución y proyectos:** `Nina.sln`, `src/*/*.csproj` (4), `tests/*/*.csproj` (3), `Directory.Packages.props`, `Directory.Build.props`, `global.json`.

**Application — módulos de pedidos y pagos (H1/H2/H3):**

- Commands: `CreateOrderCommand`, `ChangeOrderStatusCommand`, `CancelOrderCommand`, `RegisterPaymentCommand`, `VoidPaymentCommand`, `RegisterRefundCommand`.
- Handlers: `CreateOrderHandler`, `ChangeOrderStatusHandler`, `CancelOrderHandler`, `RegisterPaymentHandler`, `VoidPaymentHandler`, `RegisterRefundHandler`.
- DTO: `OrderDtos.cs`, `PaymentDtos.cs`, `SalesDtos.cs`.
- Interfaces: `IClientRepository`, `IProductRepository`, `IOrderRepository`, `IPaymentRepository`, `IUnitOfWork`, `ISalesQueries`, `ICurrentUser`.
- Validaciones: `Common/Validation/Validation.cs` (los mensajes solo validan formato/ids — sin topes de cantidad distintos de `quantity > 0` del dominio).

**Application — operaciones financieras (H6):** `Common/Financials/PaymentTotals.cs`, `Common/Abstractions/ICurrentUser.cs`, `IDateTime.cs`.

**Dominio (solo lectura, sin modificaciones):** `Orders/Order.cs` (`EnsureCanRegisterPayment`, `ApplyFinancialUpdate`, `Cancel`), `Payments/Payment.cs` (`Void`, `RegisterRefund`), `Orders/OrderCalculator.cs`, `Orders/PaymentStatusResolver.cs`.

**Pruebas:** `tests/Nina.UnitTests/Application/**` (fakes + 7 clases), `tests/Nina.UnitTests/Orders/FinancialCoherenceTests.cs` (solo lectura), `tests/Nina.ArchitectureTests/**` (solo lectura).

**Infraestructura/NU1903 (§6/§7):** `src/Nina.Infrastructure/Nina.Infrastructure.csproj`, `src/Nina.Api/Nina.Api.csproj`, `tests/Nina.IntegrationTests/Nina.IntegrationTests.csproj`, `obj/project.assets.json` de Api e IntegrationTests.

---

## 3. Correcciones realizadas

### 3.1 D-17 — autorización de anulaciones y devoluciones (H1)

| Archivo | Cambio |
|---|---|
| `Common/Abstractions/ICurrentUser.cs` | Ampliado el contrato: `UserId` + **`IsAuthenticated`** + **`Role` (`UserRole?`)**. Justificación: con solo `UserId` era imposible distinguir "sin sesión" de "sin rol"; no se añade nada que FASE 6 no pueda rellenar desde el token. |
| `Common/Abstractions/CurrentUserExtensions.cs` | **Nuevo:** `EnsureAdmin()` — guardas de autorización de Application. Sin sesión o `UserId` vacío → `AuthenticationException` (`auth.unauthenticated`, 401); sesión sin `Admin` → `AuthorizationException` (`auth.forbidden`, 403). |
| `Common/Exceptions/AppExceptions.cs` | Nueva **`AuthorizationException`** (`AppException` → `auth.forbidden`), coherente con la taxonomía existente; documentación actualizada (400/401/403/404/409/422). |
| `Payments/Handlers/VoidPaymentHandler.cs` | `currentUser.EnsureAdmin()` como **primera** instrucción (la autorización precede a la validación de formato: 401/403 antes que 400). |
| `Payments/Handlers/RegisterRefundHandler.cs` | Ídem. |
| `tests/.../Fakes/RepositoryFakes.cs` | `FakeCurrentUser` implementa los miembros nuevos: por defecto autenticado con rol `Admin` (perfil que D-17 exige); las pruebas de autorización crean instancias explícitas. |
| `tests/.../PaymentUseCaseTests.cs` | **+6 pruebas** (§4.3). |

### 3.2 Concepto de stock (H2, H3)

- **No había ninguna regla de stock que eliminar** (verificado en §5): las únicas reglas de línea son `quantity > 0`, producto obligatorio y producto activo — todas legítimas y conservadas.
- **Renombrado** (Application + sus pruebas, sin cambio de comportamiento): `StockTotalsRow` → **`OrderBalancesRow`**, `GetStockTotalsAsync` → **`GetOrderBalancesAsync`** (en `ISalesQueries`, `GetSalesSummaryHandler`, `GetDashboardSummaryHandler`, `FakeSalesQueries`).
- Nombres de prueba corregidos: `GetSalesSummary_sums_flows_and_use**s_order_balances**`, `GetDashboardSummary_combines_sales_**balances**_and_scheduled_deliveries`.
- Comentarios aclaratorios en `SalesDtos.cs` e `ISalesQueries.cs`: los campos son **saldos financieros**, no existencias (Nina no tiene inventario, FASE 1 §3).
- **Corrección puntual en `docs/fase-4-application-cqrs.md`:** la línea que describía la prueba "stock insuficiente" se sustituyó por la descripción real (H2) y el desglose por archivo se ajustó al conteo real (H5). **No se reescribió el informe.**

### 3.3 Informe FASE 4 — afirmación sobre Infrastructure (H4)

Corregida la frase "`Nina.Infrastructure` (no existe aún)" por el estado real: proyecto esqueleto de FASE 2 sin código (§6). El resto del informe se conserva intacto.

### 3.4 Archivos modificados en esta fase (Application y sus pruebas, más lo indicado)

```
src/Nina.Application/Common/Abstractions/ICurrentUser.cs            (ampliado)
src/Nina.Application/Common/Abstractions/CurrentUserExtensions.cs   (nuevo)
src/Nina.Application/Common/Exceptions/AppExceptions.cs             (+AuthorizationException)
src/Nina.Application/Payments/Handlers/VoidPaymentHandler.cs        (+EnsureAdmin)
src/Nina.Application/Payments/Handlers/RegisterRefundHandler.cs     (+EnsureAdmin)
src/Nina.Application/Abstractions/ISalesQueries.cs                  (renombre + docs)
src/Nina.Application/Sales/Handlers/GetSalesSummaryHandler.cs       (renombre)
src/Nina.Application/Dashboard/Handlers/GetDashboardSummaryHandler.cs (renombre)
src/Nina.Application/Sales/Dtos/SalesDtos.cs                        (docs)
tests/Nina.UnitTests/Application/Fakes/RepositoryFakes.cs           (+miembros de ICurrentUser)
tests/Nina.UnitTests/Application/Fakes/PortFakes.cs                 (renombre)
tests/Nina.UnitTests/Application/PaymentUseCaseTests.cs             (+6 pruebas D-17)
tests/Nina.UnitTests/Application/SalesDashboardReportTests.cs       (renombre)
docs/fase-4-application-cqrs.md                                     (2 correcciones puntuales)
docs/fase-4.1-auditoria-correctiva.md                               (nuevo — este documento)
```

**No se modificó nada más:** `git status` sigue limitado a Application, sus pruebas, los cambios preexistentes de FASE 3.1 (Dominio) y `docs/`. Cero paquetes nuevos (§8 de FASE 4 intacto: solo Mediator 3.0.2).

---

## 4. Resultado de la revisión D-17

**Decisión (FASE 1 §15):** D-17 = **(a) Solo `Admin`** para anulaciones y devoluciones. Roles disponibles: `Admin`/`Operator` (§11.1) — **no se inventó ningún rol nuevo**.

### 4.1 Contrato y guardas

| Requisito | Implementación |
|---|---|
| Anular pagos requiere autenticado + `Admin` | `VoidPaymentHandler`: `currentUser.EnsureAdmin()` |
| Registrar devoluciones requiere autenticado + `Admin` | `RegisterRefundHandler`: `currentUser.EnsureAdmin()` |
| Rechaza no autenticados | `IsAuthenticated == false` o `UserId == Guid.Empty` → `AuthenticationException` (`auth.unauthenticated`, mapeo 401 en FASE 5) |
| Rechaza sin el rol | `Role != UserRole.Admin` → `AuthorizationException` (`auth.forbidden`, mapeo 403 en FASE 5) |
| `ICurrentUser` suficiente | Ampliado con `IsAuthenticated` y `Role` (justificado: no había forma de autorizar con solo `UserId`) |
| Excepción coherente | `AuthorizationException : AppException` (misma familia/taxonomía que `ValidationException`, `NotFoundException`, `AuthenticationException`) |
| Sin JWT ni middleware | Solo interpretación del contrato; el relleno desde token es FASE 6 |
| Sin roles nuevos | Se usa `Nina.Domain.Users.UserRole` (`Admin`/`Operator`) |

### 4.2 Auditoría y confianza en la identidad

| Operación | Campo de auditoría | Fuente | ¿Viene del comando? |
|---|---|---|---|
| `VoidPayment` | `VoidedBy` (+`VoidedAt` del reloj) | `currentUser.UserId` | **No** — `VoidPaymentCommand` solo trae `PaymentId` y `Reason` |
| `RegisterRefund` | `CreatedBy` (+`RefundedAt` del reloj) | `currentUser.UserId` | **No** — `RegisterRefundCommand` solo trae `PaymentId`, `Amount`, `Reason` |
| `RegisterPayment` | `CreatedBy` | `currentUser.UserId` | No |
| `CreateOrder` | `CreatedBy` | `currentUser.UserId` | No |
| `CancelOrder` / `ChangeOrderStatus` | `ChangedBy` (historial) | `currentUser.UserId` | No |

Ningún comando acepta un identificador de usuario del cliente (verificado en los seis commands de pedidos/pagos).

### 4.3 Pruebas añadidas (6, todas con aserciones concretas)

| Prueba | Escenario | Aserciones clave |
|---|---|---|
| `VoidPayment_as_admin_is_allowed_and_records_the_admin_as_voidedBy` | Admin autorizado | `IsVoided`, `VoidedBy == admin.UserId`, `VoidedAt`, `SaveCount == 2` |
| `VoidPayment_as_operator_is_forbidden` | Rol `Operator` | `AuthorizationException` / `auth.forbidden`; pago **sin** anular; sin guardado extra |
| `VoidPayment_unauthenticated_is_rejected` | Sin sesión | `AuthenticationException` / `auth.unauthenticated`; pago intacto; sin guardado extra |
| `RegisterRefund_as_admin_is_allowed_and_records_the_admin_as_created_by` | Admin autorizado | `CreatedBy == admin.UserId`, `Amount`, `payment_status = Parcial`, `SaveCount == 2` |
| `RegisterRefund_as_operator_is_forbidden` | Rol `Operator` | `auth.forbidden`; `RefundedTotal == 0`; sin guardado extra |
| `RegisterRefund_unauthenticated_is_rejected` | Sin sesión | `auth.unauthenticated`; `RefundedTotal == 0`; sin guardado extra |

Las pruebas existentes de void/refund siguen válidas: `FakeCurrentUser` por defecto es autenticado **Admin** (documentado en el fake).

---

## 5. Verificación de stock e inventario

**Conclusión: no existe ninguna regla, validación, DTO, interfaz ni prueba de stock/inventario en el repositorio.** Nina excluye inventario, costos y existencias por diseño (FASE 1 §3; FASE 3 §10 para `Product`).

| Punto inspeccionado | Resultado |
|---|---|
| `CreateOrderCommand` / `CreateOrderHandler` / `CreateOrder` (dominio) | Sin control de existencias: solo valida cliente, líneas (`quantity > 0`), producto activo y precio vigente. **Conservado íntegro.** |
| `ChangeOrderStatusCommand` / `CancelOrderCommand` + handlers | Sin stock. |
| Validaciones de mensajes (`IValidatable`) | Solo ids/formato/página/rango; sin topes de cantidad. |
| DTO (`OrderDtos`, `SalesDtos`) | Sin campos de stock. |
| Interfaces de repositorios (`I*Repository`) | Sin métodos de existencias/descuento de stock. |
| Pruebas de pedidos (`OrderUseCaseTests`, 15) | **Ninguna menciona stock.** Las reglas cubiertas son: producto inactivo, cliente inactivo/inexistente, líneas vacías, id inválido — legítimas. |
| Referencias globales a `stock`/`inventario`/`existencias` en `src/` y `tests/` | **Cero** tras la corrección; solo quedan comentarios explícitos que afirman la **ausencia** de inventario (`Product.cs`, `ISalesQueries.cs`, `SalesDtos.cs`). |
| Nombre erróneo `StockTotalsRow`/`GetStockTotalsAsync` (H3) | **Renombrado** a `OrderBalancesRow`/`GetOrderBalancesAsync` (§3.2): representa saldos financieros, no existencias. |
| Descripción "stock insuficiente" en el informe FASE 4 (H2) | **Corregida** (§3.2): prueba inexistente; el informe ahora describe las 15 pruebas reales. |

No se eliminó ninguna validación legítima (cantidad positiva, producto activo, integridad de líneas): **sin cambios en el comportamiento de pedidos.**

---

## 6. Estado real de `Nina.Infrastructure`

**El informe FASE 4 decía "no existe aún": es incorrecto.** Estado verificado:

| Elemento | Estado real |
|---|---|
| `src/Nina.Infrastructure/Nina.Infrastructure.csproj` | **Existe** (creado en FASE 2) |
| Entrada en `Nina.sln` | **Sí** (proyecto `src`, GUID `{7E3D2D7F-…}`) |
| Referencias | `ProjectReference` a `Nina.Application` y `Nina.Domain` (coherente con FASE 1 §9.2) |
| TargetFramework | `net10.0` |
| Código fuente (`.cs`) | **Ninguno** — sin `Persistence/`, configuraciones, migraciones, repositorios, UoW, JWT ni Serilog |
| Paquetes NuGet | **Ninguno** (sin EF Core, Npgsql, JwtBearer) |
| Compilación | Incluida en `dotnet build Nina.sln` (compila vacío, 0 errores) |
| Modificado en esta fase | **No** (verificado con `git status`: sin cambios en Infrastructure) |

**Interpretación:** FASE 2 (andamiaje) creó los 4 proyectos de la solución; la FASE 4 original (persistencia, según §16 de FASE 1) **nunca se ejecutó** — el plan se reordenó y la persistencia quedó pendiente. **No se elimina, recrea ni modifica Infrastructure en esta fase** (instrucción cumplida); su implementación es contenido de la futura fase de persistencia, pendiente de autorización.

---

## 7. Análisis de NU1903 (`System.Text.Json` 11.0.0)

### 7.1 Avisos reportados

```
warning NU1903: El paquete "System.Text.Json" 11.0.0 tiene una vulnerabilidad de gravedad alta conocida,
  https://github.com/advisories/GHSA-jhxf-6qff-p2jg
warning NU1903: El paquete "System.Text.Json" 11.0.0 tiene una vulnerabilidad de gravedad alta conocida,
  https://github.com/advisories/GHSA-mr7c-36pq-2g89
```

### 7.2 Proyecto que lo incorpora y cadena de dependencia

- **No es dependencia directa de ningún `.csproj`** (ninguno declara `PackageReference` de `System.Text.Json`).
- **Proyecto donde se resuelve:** `Nina.Api` (2 avisos). `Nina.IntegrationTests` repite los 2 avisos **por herencia** vía `<ProjectReference Include="..\..\src\Nina.Api\Nina.Api.csproj">` (mismo grafo de restauración).
- **Cadena transitiva exacta** (leída de `src/Nina.Api/obj/project.assets.json`):

```
Nina.Api (directo) → Serilog.AspNetCore 11.0.1
                   → Serilog.Settings.Configuration 11.0.1
                   → Microsoft.Extensions.DependencyModel 11.0.0
                   → System.Text.Json 11.0.0        ← paquete vulnerable
```

- `Nina.Domain`, `Nina.Application`, `Nina.UnitTests` y `Nina.ArchitectureTests`: **no incluyen el paquete** (cero avisos NU1903 en estos proyectos).

### 7.3 Avisos de seguridad concretos

| Advisory | CVE | Severidad | Debilidad | Descripción | Paquete afectado | Versión corregida |
|---|---|---|---|---|---|---|
| `GHSA-jhxf-6qff-p2jg` | CVE-2026-128145 | **Alta (CVSS 7.5)** | CWE-407 (complejidad algorítmica ineficiente) | Validar JSON/CBOR manipulado puede consumir CPU excesiva → denegación de servicio sin autenticación | `System.Text.Json` `>= 10.0.0, <= 10.0.15` y `= 11.0.0` | **10.0.16 / 11.0.1** |
| `GHSA-mr7c-36pq-2g89` | CVE-2026-136570 | **Alta (CVSS 7.5)** | CWE-770 (asignación de recursos sin límites) | Caché ilimitada de nombres de propiedad en `System.Text.Json` agota memoria → denegación de servicio | `System.Text.Json` `>= 10.0.0, <= 10.0.15` y `= 11.0.0` | **10.0.16 / 11.0.1** |

Ambos publicados por Microsoft el 2026-12-08 (dotnet/runtime). La versión **11.0.0 que resolvemos está afectada**; **11.0.1** es la corregida en la rama 11.x (10.0.16 en la rama 10.x).

### 7.4 Impacto y recomendación (NO aplicada — requiere autorización)

**No se actualizó ningún paquete** (instrucción de la fase cumplida).

| Opción | Detalle | Impacto |
|---|---|---|
| **Recomendada:** fijar `System.Text.Json` **11.0.1** | Añadir `<PackageVersion Include="System.Text.Json" Version="11.0.1" />` en `Directory.Packages.props` + `<PackageReference Include="System.Text.Json" />` en `src/Nina.Api/Nina.Api.csproj` (CPM). Al ser transitivo vía Api, `Nina.IntegrationTests` lo hereda automáticamente. | Parche de seguridad dentro de la misma rama mayor (11.0.x): riesgo bajo. Requiere tocar `Directory.Packages.props` y `Nina.Api.csproj` — **fuera del alcance Application** de esta fase. |
| Alternativa: bajar a 10.0.16 | Alineado con el TFM `net10.0` | Puede entrar en conflicto con el rango mínimo que exige `Microsoft.Extensions.DependencyModel 11.0.0` (≥ 11.0.0); no verificado, menos recomendable sin probar. |
| Subir `Serilog.AspNetCore` | No aplica: 11.0.1 es actual y su cadena es la que fija `DependencyModel 11.0.0` | — |

**Impacto de actualizarlo:** solo reemplaza el binario de una librería estándar usada por la cadena de Serilog/DependencyModel (lectura/escritura JSON de configuración); API estable entre parches. La verificación estándar (restore + build Release + suite completa) se ejecutaría al autorizar el cambio.

**Observación adicional (entorno, no del repo):** el runtime instalado es **`Microsoft.NETCore.App 10.0.15`** y el SDK **10.0.404**; el mismo par de advisories afecta también a los paquetes de runtime **`>= 10.0.0, <= 10.0.15`** (corregidos en **10.0.16**). Actualizar el SDK/runtime de la máquina es un cambio de entorno que requiere autorización explícita (misma naturaleza que D-15); queda como recomendación en §9.

---

## 8. Pruebas y resultados exactos

Ejecutados en PowerShell 5.1 desde la raíz del repositorio (salida en español):

**1) `dotnet restore Nina.sln`**

```
Todos los proyectos están actualizados para la restauración.
```

(con los 4 avisos NU1903 de §7, preexistentes y no introducidos en esta fase)

**2) `dotnet build Nina.sln -c Release --no-restore`**

```
    4 Advertencia(s)
    0 Errores

Tiempo transcurrido 00:00:02.36
```

Las 4 advertencias son **NU1903** (2 avisos × `Nina.Api` y `Nina.IntegrationTests`); **0 avisos de compilación (CS)**.

**3) `dotnet test --solution Nina.sln -c Release --no-build`**

```
Resumen de la serie de pruebas: Correcta!
  total: 250
  error: 0
  correcto: 250
  omitido: 0
  duración: 1s 946ms
```

**Desglose por proyecto:**

| Proyecto | Pruebas | Resultado |
|---|---|---|
| `Nina.ArchitectureTests` | 11 | 11/11 ✅ |
| `Nina.IntegrationTests` | 6 | 6/6 ✅ |
| `Nina.UnitTests` | **233** | 233/233 ✅ |
| **Total** | **250** | **250/250 — 0 errores, 0 omitidas** |

**Composición de UnitTests (233):** 158 de dominio (FASE 3 + 3.1, intactas) + 75 de Application = **69 de FASE 4 + 6 nuevas de FASE 4.1**.

**Dependencias:** cero paquetes añadidos o actualizados en esta fase (`Directory.Packages.props` sin cambios; sigue solo Mediator 3.0.2 como aporte de FASE 4).

**Alcance de cambios verificado con `git status`:** Application, sus pruebas, los cambios preexistentes de FASE 3.1 (Dominio) y `docs/`. Sin EF Core, DbContext, migraciones, repositorios concretos, PostgreSQL, endpoints, JWT, Infrastructure ni FASE 5.

---

## 9. Pendientes y recomendaciones

### 9.1 Requieren autorización explícita

| # | Pendiente | Recomendación |
|---|---|---|
| 1 | **NU1903 `System.Text.Json`** (§7.4) | Fijar **11.0.1** vía CPM (`Directory.Packages.props` + `Nina.Api.csproj`); toca archivos fuera de Application → espera autorización. Verificación: restore + build + suite. |
| 2 | **SDK/runtime 10.0.15 → 10.0.16** (entorno) | Los mismos CVE afectan al runtime instalado; requiere actualizar el SDK de la máquina (misma naturaleza que D-15). |
| 3 | **FASE 5 (Application/API) o la fase de persistencia que corresponda** | No iniciada. `Nina.Infrastructure` sigue vacío (§6). |
| 4 | **Commits en Git** | Nada está committeado (FASE 3.1, FASE 4 y 4.1 pendientes); no se pidió commit. |

### 9.2 Decisiones y bloqueos que siguen abiertos

| Tema | Estado |
|---|---|
| **D-17 en capa HTTP** | Application ya autoriza; mapear `auth.unauthenticated`→401 y `auth.forbidden`→403 + popular `ICurrentUser` desde JWT = FASE 5/6. |
| **D-11 — refresh token** | Pendiente (login sin token; JWT es FASE 6). |
| **D-06 — base de ventas** | Pendiente (el resumen expone ambas series). |
| **`UpdateOrder`** | Bloqueado: sin API de mutación aprobada en el dominio (consistente con FASE 1 §10.1 y FASE 3). |
| **D-16(ii)** | Comportamiento (y) vigente y probado; confirmación de negocio ya registrada en FASE 3.1. |
| **Mapeo de `DomainException`** | FASE 5 decide 409/422 por código (sin cambios). |

### 9.3 Recomendaciones menores

1. Mantener `ICurrentUser.EnsureAdmin()` como única guarda de rol en Application; si en el futuro aparecen más operaciones sensibles (p. ej. `DeactivateClient`, FASE 1 §12.2 exige Admin), reutilizar la misma extensión.
2. Si algún día se aprueba `UpdateOrder`, añadir sus pruebas junto a `OrderUseCaseTests` (15 actuales).
3. Corregir en FASE 5 la documentación de runtime: el repo apunta a `net10.0` y el entorno debe quedar en 10.0.16+ para eliminar por completo los advisories.

---

## 10. Criterio de finalización

- ✅ D-17 implementada en Void/RegisterRefund con `ICurrentUser` ampliado, `AuthorizationException` y 6 pruebas (Admin/Operator/no autenticado × 2 operaciones).
- ✅ Sin ninguna regla ni referencia a stock/inventario en Application; nombres corregidos; informe FASE 4 corregido puntualmente (sin sobrescribirlo).
- ✅ `Nina.Infrastructure` documentada con su estado real (esqueleto FASE 2, sin código), sin tocarla.
- ✅ Coherencia financiera verificada (D-04, D-16(ii), D-03, anulados, `RowVersion`, un solo `SaveChangesAsync`, auditoría desde `ICurrentUser`): sin cambios en reglas aprobadas.
- ✅ NU1903 investigado a fondo; **sin actualizar paquetes**, con recomendación fundamentada.
- ✅ Build Release: **0 errores** (4 avisos NU1903 preexistentes, 0 CS). Suite: **250/250, 0 omitidas**.

**Me detengo aquí.** No se inició la FASE 5 ni ninguna otra fase; quedo a la espera de revisión y autorización explícita.
