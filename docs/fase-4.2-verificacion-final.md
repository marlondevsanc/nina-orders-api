# FASE 4.2 — Verificación final de Application

> **Repositorio:** `nina-orders-api`
> **Fecha:** 2026-12-12
> **Estado:** Verificación completada, correcciones aplicadas, suite en verde. **Espera revisión y autorización explícita.**
> **Fuentes de verdad leídas antes de empezar:** `docs/fase-1-auditoria-arquitectura.md` (§5.6 indicadores, §11.1 roles, §12.2/§12.3 endpoints-roles, §15 decisiones D-06/D-17, §5.7 consistencia transaccional), `docs/fase-3-dominio.md` (§12 decisiones), `docs/fase-3.1-correcciones-dominio.md`, `docs/fase-4-application-cqrs.md` (íntegro), `docs/fase-4.1-auditoria-correctiva.md` (íntegro). `AGENTS.md` sigue sin existir (comprobado en FASE 4.1).
> **Alcance de cambios:** `src/Nina.Application/**`, `tests/Nina.UnitTests/Application/**` y este documento. **No** se modificó `Nina.Domain` (las modificaciones que `git status` muestra en Dominio son las preexistentes de FASE 3.1), `Nina.Infrastructure`, `Nina.Api`, `Directory.Packages.props`, paquetes NuGet, JWT, endpoints ni persistencia. **No** se inició la FASE 5. **No** se hicieron commits.
> **Informes anteriores no se sobrescribieron** (fase-4 y fase-4.1 intactos).

---

## 1. Archivos inspeccionados

**Documentación:** la indicada en la cabecera, más verificación puntual de §12.2/§12.3 (tablas de rol por endpoint), §11.1 (`Admin` = todo; `Operator` = "clientes, productos (**consulta**), pedidos, registro de pagos") y D-06 (`(c) — exponer filtro basis=registered|delivered con default registered`).

**Application — operaciones candidatas a protección (los 31 mensajes):**

- Commands: `CreateClient`, `UpdateClient`, `DeactivateClient`; `CreateProduct`, `UpdateProduct`, `DeactivateProduct`, `ActivateProduct`; `CreateOrder`, `ChangeOrderStatus`, `CancelOrder`; `RegisterPayment`, `VoidPayment`, `RegisterRefund`; `Login`.
- Queries: `ListClients`, `GetClientById`; `ListProducts`, `GetProductById`; `ListOrders`, `GetOrderById`, `GetOrderByNumber`; `ListOrderPayments`, `ListPaymentRefunds`; `GetSalesSummary`, `GetIncomeSeries`; `GetDashboardSummary`; `GetOrdersReport`, `GetSalesReport`, `GetPaymentsReport`, `GetRefundsReport`; `GetUserById`.
- Contratos: `ICurrentUser`, `CurrentUserExtensions.EnsureAdmin`, `IUnitOfWork`, `ISalesQueries`, `IReportQueries`, `IDashboardQueries`, `Validation.DefinedEnum/DateRange`.

**Application — D-06:** `GetSalesSummaryQuery/Handler`, `GetIncomeSeriesQuery/Handler`, `GetSalesReportQuery/Handler` + `SalesReportDto`, `SalesDtos.cs` (`SalesSummaryDto`, `IncomeSeriesDto`), `ReportPeriodAggregator`, `DashboardDtos`, `GetDashboardSummaryHandler`.

**Dominio (solo lectura):** `Clients/Client.cs`, `Products/Product.cs` (campos de auditoría), `Orders/Order.cs`, `Payments/Payment.cs`.

**Pruebas:** los 8 archivos de `tests/Nina.UnitTests/Application/` + fakes (`RepositoryFakes`, `PortFakes`).

---

## 2. Hallazgos y correcciones

| # | Hallazgo | Severidad | Corrección |
|---|---|---|---|
| **H1** | **D-17/§12 estaba incompleta:** de las operaciones que FASE 1 asigna a `Admin`, solo `VoidPayment` y `RegisterRefund` estaban protegidas (FASE 4.1). **Sin protección:** `DeactivateClient`, `CreateProduct`, `UpdateProduct`, `DeactivateProduct`, `ActivateProduct` (§12.2/§11.1) y las 6 consultas `Admin` de §12.3 (`GetSalesSummary`, `GetIncomeSeries`, los 4 informes). | **Alta** (seguridad) | ✅ `currentUser.EnsureAdmin()` como primera instrucción en **11 handlers** + **33 pruebas** (§3) |
| **H2** | **`SaveCount == 2` era ambiguo:** el contador sí invoca `IUnitOfWork.SaveChangesAsync()`, pero es **acumulado por prueba**; el 2 venía del setup (`PayAsync` = 1) + la operación (1). Podía leerse como "2 guardados de un mismo caso de uso". | Media (pruebas) | ✅ Documentación del fake + `Reset()` + aserciones exactas **1** (permitidas) / **0** (rechazadas) + prueba nueva (§4) |
| **H3** | **D-06 no estaba cumplida:** no existía el filtro `basis`; exponer dos series paralelas **no** es el filtro que exige D-06(c) (y la serie de ingresos solo traía la registrada). | Media (decisión aprobada pendiente) | ✅ `SalesBasis` + `basis` en las 3 consultas de ventas + `SalesCount`/`SalesTotal` según la base + **5 pruebas** (§5) |
| H4 | `CreateProductHandler` no llama `EnsureValid` | Ninguna | Comprobado: `CreateProductCommand` **no** implementa `IValidatable` (lo valida el agregado `Product`) — sin defecto |
| H5 | `ActivateProductCommand` no aparece en §12.2 (FASE 1 solo lista Create/Update/Deactivate) | Baja | Protegido como `Admin` derivado de **§11.1** (a Operator solo se le da *consulta* de productos) y por simetría con `DeactivateProduct` (§3.2) — documentado, sin inventar roles |

---

## 3. Cobertura completa de D-17 y del rol `Admin`

### 3.1 Matriz completa (31 mensajes de Application)

| Operación | Rol FASE 1 | Protección | Estado |
|---|---|---|---|
| `VoidPayment` | Admin (§12.2, D-17) | `EnsureAdmin` | ✅ FASE 4.1 |
| `RegisterRefund` | Admin (§12.2, D-17) | `EnsureAdmin` | ✅ FASE 4.1 |
| `DeactivateClient` | Admin (§12.2) | `EnsureAdmin` | ✅ **nuevo** |
| `CreateProduct` | Admin (§12.2) | `EnsureAdmin` | ✅ **nuevo** |
| `UpdateProduct` | Admin (§12.2) | `EnsureAdmin` | ✅ **nuevo** |
| `DeactivateProduct` | Admin (§12.2) | `EnsureAdmin` | ✅ **nuevo** |
| `ActivateProduct` | Admin (§11.1: Operator solo *consulta* productos; inversa de Deactivate) | `EnsureAdmin` | ✅ **nuevo** |
| `GetSalesSummary` | Admin (§12.3) | `EnsureAdmin` | ✅ **nuevo** |
| `GetIncomeSeries` | Admin (§12.3) | `EnsureAdmin` | ✅ **nuevo** |
| `GetOrdersReport` | Admin (§12.3) | `EnsureAdmin` | ✅ **nuevo** |
| `GetSalesReport` | Admin (§12.3) | `EnsureAdmin` | ✅ **nuevo** |
| `GetPaymentsReport` | Admin (§12.3) | `EnsureAdmin` | ✅ **nuevo** |
| `GetRefundsReport` | Admin (§12.3) | `EnsureAdmin` | ✅ **nuevo** |
| `CreateClient`, `UpdateClient` | Operator+ (§12.2) | Sin guarda en handler | Documentado: autenticación/rol en el borde HTTP (§11.5 `[Authorize]` global, FASE 5) |
| `CreateOrder`, `ChangeOrderStatus`, `CancelOrder`, `RegisterPayment` | Operator+ (§12.2) | Sin guarda en handler | Ídem |
| `ListClients/GetClientById`, `ListProducts/GetProductById`, `ListOrders/GetOrderById/GetOrderByNumber`, `ListOrderPayments/ListPaymentRefunds`, `GetDashboardSummary` | Operator+ (§12.3) | Sin guarda | Ídem |
| `Login` | Anónimo (§12.2) | Sin guarda | Correcto |
| `GetUserById` | **Sin decisión en FASE 1** (solo existe `GET /auth/me` = Autenticado) | Sin guarda | Documentado §7: si el propietario lo desea, es un `EnsureAdmin` de una línea |

**Reglas respetadas:** roles tomados literalmente de §11.1/§12.2/§12.3 — **ningún rol nuevo**, ninguna operación `Operator+` fue convertida en `Admin`. `EnsureAdmin()` sigue siendo la única guarda de rol (reutilizada, FASE 4.1).

### 3.2 Orden, autenticación y actor

- **Orden:** `EnsureAdmin()` **siempre antes** de `EnsureValid()` y de tocar repositorios → 401/403 precede a 400 y no se lee ni escribe nada si se rechaza (verificado por aserciones `SaveCount == 0` y estado intacto en las 18 pruebas de rechazo).
- **Autenticación:** incluida en `EnsureAdmin` (`IsAuthenticated == false` o `UserId` vacío → `AuthenticationException` / `auth.unauthenticated`; rol ≠ `Admin` → `AuthorizationException` / `auth.forbidden`).
- **Actor desde `ICurrentUser`:** `VoidPayment` → `VoidedBy`, `RegisterRefund` → `CreatedBy` (ambos desde `ICurrentUser.UserId`, comandos sin ningún id de usuario — verificado). `Client` y `Product` **no tienen campos de auditoría** en el dominio (grep en `Client.cs`/`Product.cs`: sin `ChangedBy/DeactivatedBy/...`) y sus commands tampoco traen usuario → no hay identificador de actor que pudiera venir del cliente. Ningún command de toda Application acepta un id de usuario (grep final: 0 coincidencias).
- **JWT/middleware:** no se implementó ninguno; `ICurrentUser` sigue siendo solo un contrato (FASE 6 lo rellena desde el token).

### 3.3 Pruebas de autorización (39 en total)

| Grupo | Pruebas | Ubicación |
|---|---|---|
| `VoidPayment`/`RegisterRefund` × Admin/Operator/no autenticado | 6 (FASE 4.1, ajustadas §4) | `PaymentUseCaseTests` |
| 11 operaciones × Admin/Operator/no autenticado | **33 nuevas** | **`AdminAuthorizationTests`** (nuevo) |

Cada prueba afirma: código exacto (`auth.forbidden` / `auth.unauthenticated`), estado **intacto** en rechazos, y **`SaveCount == 0`** en rechazos (no se escribe nada) / **`== 1`** en autorizados.

---

## 4. Verificación de `SaveChangesAsync` (número real de guardados)

### 4.1 Investigación

- **`IUnitOfWork`** (`Abstractions/IUnitOfWork.cs`): interfaz de **un solo método** `SaveChangesAsync`; su documentación exige **UNA llamada por caso de uso** (FASE 1 §5.7/§8.2) y que Infrastructure la convierta en una única transacción.
- **`FakeUnitOfWork`**: incrementa `SaveCount` **únicamente** dentro de `SaveChangesAsync` — es decir, **sí cuenta invocaciones al UnitOfWork** y no otra operación.
- **Por qué las pruebas de FASE 4.1 esperaban `== 2`:** el contador es **acumulado por prueba**. En `VoidPayment_as_admin…` y `RegisterRefund_as_admin…` el flujo era `PayAsync` (caso de uso 1 → 1 guardado) **+** la operación bajo prueba (caso de uso 2 → 1 guardado) = **2**. No significaba "dos guardados del mismo caso de uso".
- **Cada handler ejecuta exactamente una** `await unitOfWork.SaveChangesAsync` (grep: los 13 handlers mutantes × 1; los 13 handlers de consulta × 0). **No se añadió ningún guardado** para la autorización: `EnsureAdmin()` lanza antes de llegar al UnitOfWork.

### 4.2 Correcciones aplicadas

1. `FakeUnitOfWork` documentado (contador acumulado; qué significa cada cifra) + **`Reset()`** nuevo.
2. Ajustadas las aserciones para demostrar **exactamente 1 invocación por caso de uso** (tras `Reset()`): 8 pruebas de `PaymentUseCaseTests` (las 6 de autorización → `1`/`0`, `VoidPayment_keeps_the_row…` → `1`, `VoidPayment_with_refunds…` rechazo → `0`, `RegisterPayment_accumulates…` → `1` por cada pago), `ClientUseCaseTests.UpdateClient` (antes `==2` con nombre "saves_once" → `1` por caso) y `ProductUseCaseTests.Deactivate_and_activate` (antes `==3` → `1` por caso).
3. Nueva prueba **`Each_financial_use_case_invokes_the_unit_of_work_exactly_once`**: pago → 1, pago → 1, devolución → 1, anulación → 1 (con `Reset()` entre casos).

### 4.3 Invocaciones exactas por caso de uso

| Caso de uso | `SaveChangesAsync` | Evidencia |
|---|---|---|
| `RegisterPayment` | **1** | prueba `…in_one_transaction` + `Each_financial…` |
| `VoidPayment` (autorizado) | **1** | `Each_financial…` + `VoidPayment_keeps_the_row…` |
| `RegisterRefund` (autorizado) | **1** | `Each_financial…` + `RegisterRefund_as_admin…` |
| `VoidPayment`/`RegisterRefund` rechazados (rol/sesión/regla de dominio) | **0** | aserciones `SaveCount == 0` |
| `CreateOrder` / `ChangeOrderStatus` / `CancelOrder` | **1** | `OrderUseCaseTests` (rechazos = 0) |
| `CreateClient` / `UpdateClient` / `DeactivateClient` | **1** cada uno | `ClientUseCaseTests`, `AdminAuthorizationTests` |
| `CreateProduct` / `UpdateProduct` / `DeactivateProduct` / `ActivateProduct` | **1** cada uno | `ProductUseCaseTests`, `AdminAuthorizationTests` |
| Cualquier query (13) | **0** | sin `IUnitOfWork` en los handlers |

---

## 5. Estado de D-06 (base de fechas de ventas)

### 5.1 Qué exige la decisión

**D-06 (FASE 1 §15, opción (c) elegida):** *"exponer filtro `basis=registered|delivered` con default `registered`"*. §5.6 define el indicador **ventas registradas** = `Σ total` de pedidos **no cancelados** por `registered_at` *(… "o `scheduled_delivery_at`/`delivered_at` con filtro `basis` — D-06")*, con regla de no mezclar criterios de fecha en un mismo indicador.

### 5.2 Estado anterior (hallazgo H3)

- **No existía ningún parámetro `basis`** en `GetSalesSummaryQuery`, `GetIncomeSeriesQuery` ni `GetSalesReportQuery`.
- Resumen e informe exponían **las dos series en paralelo** (`OrdersRegistered*` y `OrdersDelivered*`); la **serie de ingresos solo traía la registrada**. Exponer dos series **no** es el filtro de D-06(c): no había forma de pedir la lectura "entregados" ni de saber cuál rige.

### 5.3 Cómo distingue los resultados hoy (tras la corrección)

| Elemento | Registrados | Entregados |
|---|---|---|
| Puerto `ISalesQueries.GetDailyAsync` | `OrdersRegistered`/`OrdersRegisteredTotal` — pedidos **no cancelados** por **`registered_at`** | `OrdersDelivered`/`OrdersDeliveredTotal` — pedidos por su **fecha de transición a `Entregado`** (criterios documentados en el puerto: *"nunca se mezclan"*, §5.6) |
| Filtro | `SalesBasis.Registered` (**default** de D-06) | `SalesBasis.Delivered` |
| Aplicación | `SalesSummaryDto.SalesCount/SalesTotal`, `IncomeSeriesDto.SalesCount/SalesTotal`, `SalesReportDto.SalesCount/SalesTotal` toman la serie elegida; las series crudas siguen visibles en resumen e informe | ídem |
| Validación | `DefinedEnum(Basis, "filter.basis_invalid")` en las 3 consultas (valor no definido → 400) | ídem |

**Fechas e intervalos por métrica (§5.6, verificado en los contratos):** ventas registradas → `registered_at`; entregas → fecha de entrega; cobros → `paid_at`; devoluciones → `refunded_at`; saldos → instantáneo global (no de rango). Intervalo **semiabierto `[from, to)` en UTC**: Application valida `from < to` (`filter.range_invalid`) y pasa los instantes al puerto, que filtra cada métrica con **su** campo; la conversión `America/Managua → UTC` queda (como ya documentaba FASE 4) en el borde de la API (§12.1, FASE 5).

### 5.4 Cambio mínimo aplicado (solo Application, sin datos inventados ni persistencia)

1. **Nuevo** `Common/Reporting/SalesBasis.cs` (`Registered` = 0 default, `Delivered` = 1) — implementa literalmente `basis=registered|delivered`.
2. **3 queries** ganan `SalesBasis Basis = SalesBasis.Registered` + `DefinedEnum`.
3. **3 DTOs** ganan `Basis`, `SalesCount`, `SalesTotal` (ventas del período **según el filtro**); no se quitó ni renombró ningún campo existente.
4. **3 handlers** seleccionan la serie según `query.Basis`.
5. **5 pruebas nuevas:** default `registered` con ambas series visibles; `delivered` en resumen, serie e informe; rechazo de `basis` desconocido.

**Sin cambios (documentado, no es una omisión):**

- **`GetDashboardSummary`**: no aplica `basis` — el dashboard (§4 M7) expone **KPIs distintos** (`OrdersRegistered` y `OrdersDelivered` son métricas separadas, no un único indicador "ventas").
- **Informes de pedidos/pagos/devoluciones**: son **listados de filas** con su propio criterio temporal (`registered_at`/`paid_at`/`refunded_at`); no agregan el indicador "ventas", por lo que D-06 no les aplica.

### 5.5 Qué depende de infraestructura (no implementado aquí)

- `GetDailyAsync` debe **materializar** ambos criterios de fecha (filtro por `registered_at` vs fecha de entrega en `[from, to)`, agrupación por día calendario America/Managua) y `GetOrderBalancesAsync` los saldos: el **contrato ya está definido y documentado** en `ISalesQueries` (§5.6); su ejecución SQL es FASE 5. Application **no** introdujo lógica de persistencia, no inventó fechas ni tocó puertos.

---

## 6. Pruebas y resultados

Ejecutado en PowerShell 5.1 desde la raíz, con los tres comandos exigidos:

**1) `dotnet restore Nina.sln`**

```
Todos los proyectos están actualizados para la restauración.
```

con **4 avisos NU1903** (no ocultos — §7):

```
warning NU1903: El paquete "System.Text.Json" 11.0.0 tiene una vulnerabilidad de gravedad alta conocida,
  https://github.com/advisories/GHSA-jhxf-6qff-p2jg        (Nina.Api y Nina.IntegrationTests)
warning NU1903: El paquete "System.Text.Json" 11.0.0 tiene una vulnerabilidad de gravedad alta conocida,
  https://github.com/advisories/GHSA-mr7c-36pq-2g89        (Nina.Api y Nina.IntegrationTests)
```

**2) `dotnet build Nina.sln -c Release --no-restore`**

```
    4 Advertencia(s)
    0 Errores

Tiempo transcurrido 00:00:02.15
```

Las 4 advertencias son **NU1903** (los 2 avisos de seguridad × `Nina.Api` y `Nina.IntegrationTests`); **0 avisos de compilación (CS)**.

**3) `dotnet test --solution Nina.sln -c Release --no-build`**

```
Resumen de la serie de pruebas: Correcta!
  total: 289
  error: 0
  correcto: 289
  omitido: 0
  duración: 1s 921ms
```

| Proyecto | Pruebas | Resultado |
|---|---|---|
| `Nina.ArchitectureTests` | 11 | 11/11 ✅ |
| `Nina.IntegrationTests` | 6 | 6/6 ✅ |
| `Nina.UnitTests` | **272** | 272/272 ✅ |
| **Total** | **289** | **289/289 — 0 errores, 0 omitidas** |

**Composición de UnitTests (272):** 158 de dominio (FASE 3/3.1, intactas) + **114 de Application** = 69 (FASE 4) + 6 (FASE 4.1) + **39 nuevas de FASE 4.2** (33 de la matriz de autorización + 5 de D-06 + 1 de UnitOfWork).

**Nuevas pruebas de FASE 4.2 (39):**

- `AdminAuthorizationTests` (33): por cada una de las 11 operaciones añadidas a la protección → Admin (permitido + efecto verificado), Operator (`auth.forbidden` + estado intacto + `SaveCount == 0`), no autenticado (`auth.unauthenticated` + idem).
- `SalesDashboardReportTests` (+5): base `registered` por defecto con ambas series; `delivered` en resumen/serie/informe (`SalesCount`/`SalesTotal` siguen el filtro y las series crudas se conservan); `filter.basis_invalid`.
- `PaymentUseCaseTests` (+1): `Each_financial_use_case_invokes_the_unit_of_work_exactly_once` (pago, pago, devolución, anulación → 1 guardado cada uno).

**Dependencias:** cero paquetes añadidos o actualizados; `Directory.Packages.props` sin cambios. **Alcance verificado con `git status`:** Application, sus pruebas, `docs/` y los cambios preexistentes de FASE 3.1 en Dominio. Sin EF Core, DbContext, migraciones, repositorios concretos, PostgreSQL, endpoints, JWT, Infrastructure ni FASE 5.

---

## 7. Pendientes que dependen de fases posteriores

| # | Pendiente | Fase / decisión |
|---|---|---|
| 1 | **Mapeo HTTP de la autorización:** `auth.unauthenticated` → 401, `auth.forbidden` → 403 (ProblemDetails), `[Authorize(Roles="Admin")]` por endpoint según §12.2/§12.3 y `[Authorize]` global (§11.5) para el resto | FASE 5/6 |
| 2 | **Popular `ICurrentUser`** (`UserId`, `IsAuthenticated`, `Role`) desde el JWT | FASE 6 |
| 3 | **Implementación de Infrastructure:** repositorios, `IUnitOfWork` (1 transacción + comprobación de `RowVersion`), puertos de lectura (`GetDailyAsync` con los criterios de fecha de §5.6, saldos, filtros de informes) | FASE 5 |
| 4 | **Conversión `America/Managua` → UTC** en los filtros de fecha (Application recibe UTC puro) | FASE 5 (borde de la API) |
| 5 | **NU1903 `System.Text.Json` 11.0.0** (2 advisories Altos; §7 de FASE 4.1): fijar `11.0.1` en `Directory.Packages.props` + `Nina.Api.csproj` | Requiere autorización explícita |
| 6 | **SDK/runtime 10.0.15 → 10.0.16** (los mismos CVE afectan al runtime instalado) | Entorno; requiere autorización |
| 7 | **`GetUserByIdQuery`:** FASE 1 no le asigna rol (solo `GET /auth/me` = Autenticado). Si se quiere `Admin`, basta `EnsureAdmin()` | Decisión del propietario |
| 8 | **`UpdateOrder`** (bloqueado: sin API de mutación aprobada en el dominio), **D-11** (refresh token/JWT), **D-18** (pedidos gratuitos), mapeo `DomainException` → 409/422 | Decisiones/FASE 5-6 |
| 9 | **Commits en Git:** FASE 3.1, 4, 4.1 y 4.2 siguen sin commit (no se pidió) | Autorización explícita |

---

## 8. Criterio de finalización

- ✅ **D-17/§12 completa:** las **13 operaciones** que FASE 1 asigna a `Admin` (6 commands §12.2 + `ActivateProduct` por §11.1 + 6 queries §12.3) exigen autenticación + rol `Admin` vía `EnsureAdmin()`, con el actor siempre desde `ICurrentUser` donde hay campos de auditoría y **39 pruebas** (Admin/Operator/no autenticado) que verifican también que **no se escribe nada** al rechazar.
- ✅ **Guardados verificados:** `SaveCount` sí cuenta invocaciones de `IUnitOfWork.SaveChangesAsync()`; el `== 2` era acumulado (setup + operación), ahora documentado con `Reset()` y pruebas que demuestran **exactamente 1 por caso de uso financiero** (y 0 en rechazos). Sin guardados añadidos.
- ✅ **D-06 resuelta dentro de Application:** filtro `basis` (`registered` default / `delivered`) en resumen, serie e informe de ventas, con `SalesCount`/`SalesTotal` según la base, validación `filter.basis_invalid` y 5 pruebas; fechas por métrica e intervalo `[from, to)` documentados en los contratos; lo que depende de Infrastructure queda especificado sin implementarlo. Dashboard e informes de filas quedan fuera con su justificación.
- ✅ **Restricciones cumplidas:** sin cambios en Dominio/Infrastructure/Api/paquetes, sin JWT ni endpoints, sin reglas de inventario, sin alterar decisiones financieras, sin commits, sin iniciar la FASE 5.
- ✅ **Verificación final:** restore OK · build **0 errores** (4 avisos NU1903 preexistentes, 0 CS) · suite **289/289, 0 omitidas**.

**Me detengo aquí.** No se inició ninguna otra fase; quedo a la espera de revisión y autorización explícita.
