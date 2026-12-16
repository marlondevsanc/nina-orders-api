# FASE 5.1 — Auditoría de Infrastructure y persistencia

**Fecha:** 2026-12-12
**Alcance:** auditoría técnica de **solo lectura** que prepara la implementación de EF Core + PostgreSQL (FASE 5.2).
**Restricciones cumplidas:** no se modificó ningún archivo de código, no se instalaron paquetes, no se crearon migraciones, no se implementó DbContext ni repositorios, no se tocaron entidades ni contratos, no se crearon commits, no se inició FASE 5.2. Este informe es el único archivo nuevo.

**Metodología:** todos los contratos, entidades, handlers y archivos de configuración leídos directamente del código fuente (fuente de verdad), contrastados contra los 8 documentos de fases anteriores. Cada hallazgo se marca como **[COMPROBADO]** (verificado en el código) o **[RECOMENDACIÓN]** (propuesta de diseño para FASE 5.2).

---

## 1. Estado real del proyecto

### 1.1 Compilación y pruebas **[COMPROBADO]**

- Suite completa en verde: **289/289 pruebas** (Architecture 11, Integration 6, UnitTests 272), build sin errores.
- .NET 10: SDK `10.0.405`, runtimes `10.0.16` (locales y en el contenedor `nina-api`), CI con guardia de piso 10.0.16.

### 1.2 Estructura de proyectos **[COMPROBADO]**

| Proyecto | Estado |
|---|---|
| `Nina.Domain` | Completo (FASE 3/3.1): 8 entidades/VO, servicios de dominio, invariantes. |
| `Nina.Application` | Completa (FASE 4/4.1/4.2): contratos, 30 handlers CQRS, D-06, D-17. |
| `Nina.Infrastructure` | **Vacío**: solo `Nina.Application.csproj`/`Nina.Domain.csproj` como referencias. Sin código, sin paquetes. |
| `Nina.Api` | Mínimo: `/health`, OpenAPI/SwaggerUI (solo Development), CORS, Serilog. **No llama `AddApplication()`, no registra Infrastructure, no expone endpoints de negocio.** |

### 1.3 Dependencias de persistencia **[COMPROBADO]**

- `Directory.Packages.props` (CPM + `CentralPackageTransitivePinningEnabled=true`): **no hay EF Core, no hay Npgsql**. Pin actual de `System.Text.Json 11.0.1` (parche de seguridad).
- `Directory.Build.props`: `Nullable`, `ImplicitUsings`, `TreatWarningsAsErrors=false`.
- Ningún proyecto tiene `PackageReference` a EF/Npgsql (verificado en todos los `.csproj`).

### 1.4 Despliegue y configuración **[COMPROBADO]**

- `docker-compose.yml`: `postgres:16-alpine` (healthcheck `pg_isready`) + `api`; la API ya recibe **`ConnectionStrings__Postgres`** con `Host=postgres;Port=5432;Database=...;Username=...;Password=...` (defaults `nina`/`nina` para desarrollo; producción debe sobreescribir por variables de entorno).
- `Dockerfile`: multi-stage SDK 10.0 → aspnet 10.0; restaura antes de copiar fuentes; sin secretos incrustados.
- `.dockerignore`: excluye `**/bin/`, `**/obj/`, `.git/`, `TestResults/` (corrige el falle `NETSDK1064` preexistente).
- `appsettings.json`/`appsettings.Development.json`: sin connection strings todavía (se leerá `ConnectionStrings:Postgres` en FASE 5.2).

### 1.5 Pruebas de arquitectura relevantes **[COMPROBADO]** (`tests/Nina.ArchitectureTests/ProjectStructureTests.cs`)

- `Domain` sin referencias de proyecto ni de paquete.
- `Application` referencia solo `Nina.Domain`.
- `Infrastructure` referencia `Nina.Application` + `Nina.Domain` (ya satisfecho).
- `Api` referencia `Application` + `Infrastructure`, **no** `Domain`.
- La lista **exacta** de paquetes de `Api` está fijada por test (`OpenApi`, `Serilog.AspNetCore`, `SwaggerUI`): los paquetes EF **solo** pueden agregarse en `Infrastructure` (los paquetes de `Infrastructure` no están restringidos por ningún test).
- Todos los proyectos `net10.0`; CPM habilitado; `global.json` fija SDK 10 + MTP.

---

## 2. Inventario de contratos (Auditoría A) **[COMPROBADO]**

Ubicación: `src/Nina.Application/Abstractions/`. Ninguna interfaz tiene implementación todavía.

### 2.1 Repositorios (escritura)

| Contrato | Métodos | Notas de diseño verificadas en el código |
|---|---|---|
| `IClientRepository` | `GetByIdAsync`, `AddAsync`, `ListAsync(ClientListFilter)` | Sin `Update`/`Delete`: los handlers (`UpdateClientHandler`, `DeactivateClientHandler`) **mutan la entidad devuelta por `GetByIdAsync`** y persisten vía `IUnitOfWork`. |
| `IProductRepository` | `GetByIdAsync`, `GetByIdsAsync` (lote; ids inexistentes simplemente no vuelven), `AddAsync`, `ListAsync(ProductListFilter)` | `GetByIdsAsync` es la carga por lotes de `CreateOrderHandler`. |
| `IOrderRepository` | `GetByIdAsync`, `GetByNumberAsync`, `AddAsync`, `ListAsync(OrderListFilter)`, `GetNextOrderNumberSequenceAsync` | La secuencia del número visible (D-07) **la aporta la persistencia** (secuencia en BD); Application compone con `OrderNumber.ForSequence`. |
| `IPaymentRepository` | `GetByIdAsync`, `AddAsync`, `ListByOrderIdAsync` | `ListByOrderIdAsync` devuelve **cada pago con sus devoluciones cargadas** (carga completa del agregado raíz `Payment`). |
| `IUserRepository` | `GetByUsernameAsync`, `GetByIdAsync` | **Sin `AddAsync`** (ver hallazgo H-2). Consumido por `LoginHandler` y `GetUserByIdHandler`. |

### 2.2 Unit of Work

```csharp
public interface IUnitOfWork { Task SaveChangesAsync(CancellationToken cancellationToken = default); }
```

Su documentación es explícita: Infrastructure implementará `SaveChangesAsync` como **una única transacción**, con la comprobación de `RowVersion` mediante `EnsureOrderVersionBump` (FASE de Infrastructure).

### 2.3 Puertos de consulta (solo lectura)

| Contrato | Métodos | Criterio temporal |
|---|---|---|
| `ISalesQueries` | `GetDailyAsync(fromUtc, toUtc)` → `IReadOnlyList<DailySalesRow>`; `GetOrderBalancesAsync()` → `OrderBalancesRow(PendingBalances, Excess)` | Fila por día calendario en America/Managua; criterios distintos por métrica (§5.6); saldos **no** son flujo de rango (sobre pedidos no cancelados). |
| `IDashboardQueries` | `CountScheduledDeliveriesAsync(fromUtc, toUtc)` | Cuenta `scheduled_delivery_at ∈ [fromUtc, toUtc)` (M7). |
| `IReportQueries` | `GetOrdersAsync`, `GetPaymentsAsync`, `GetRefundsAsync` | Pedidos por `registered_at`, pagos por `paid_at`, devoluciones por `refunded_at`, rangos `[from,to)` ya en UTC. |

Filas y filtros son records inmutables (`OrderReportRow`, `PaymentReportRow`, `RefundReportRow`, `*ReportFilter`) con columnas ya resueltas (p. ej. `OrderReportRow.ClientName` viene del **snapshot** de la orden, sin join).

### 2.4 Contratos consumidos desde `Common.Abstractions` (implementados en Infrastructure)

- `IDateTime.UtcNow` — reloj de aplicación (FASE 5 según su doc).
- `ICurrentUser` (`UserId`, `IsAuthenticated`, `Role`) — identidad de auditoría; su doc dice "implementación en Infrastructure/FASE 6" (token de autenticación), pero FASE 5.2 solo necesita una implementación transitoria/estable para que los handlers funcionen.
- `IPasswordHasher` (`Auth/`) — hashing/login en FASE 6.

### 2.5 Deltas informe FASE 4 §6 vs código real **[COMPROBADO] — documentación desactualizada, el código es la fuente de verdad**

| Mencionado en `fase-4-application-cqrs.md` §6 | Contrato real | Evaluación |
|---|---|---|
| `IClientRepository.ExistsByPhoneAsync` | **No existe** | **Consistente**: el dominio no tiene regla de unicidad de teléfono (`Client.Create/Update` no validan duplicados). El informe está desactualizado. |
| `IProductRepository.ExistsBySkuAsync` | **No existe** | **Consistente**: `Product` no tiene campo SKU (§3: "sin inventario"). Informe desactualizado. |
| `IPaymentRepository.ListByOrderAsync` + `ListByOrderAndMethodAsync` | Un solo `ListByOrderIdAsync` | **Consistente**: el filtro por método de pago vive en `IReportQueries.GetPaymentsAsync`, no en el repositorio del agregado. |
| `IUserRepository.AddAsync` | **No existe** | **Ver hallazgo H-2**: el seed del admin (D-11) no puede pasar por el contrato de Application. |

### 2.6 Requisito crítico de implementación inferido de los handlers **[COMPROBADO]**

Todos los handlers de escritura **mutan entidades devueltas por los repositorios** y luego llaman un único `SaveChangesAsync` (verificado en `RegisterPaymentHandler`, `VoidPaymentHandler`, `RegisterRefundHandler`, `CancelOrderHandler`, `ChangeOrderStatusHandler`, `CreateOrderHandler`, `UpdateClientHandler`, etc.). Por lo tanto:

> **Los métodos de carga de los repositorios de escritura (`GetByIdAsync`, `GetByNumberAsync`, `ListByOrderIdAsync`, `GetByIdsAsync` en flujos de mutación) DEBEN devolver entidades rastreadas por el `DbContext` (sin `AsNoTracking`).** Si se implementan con `AsNoTracking` "por rendimiento", todos los casos de uso de mutación fallarían silenciosamente (el `SaveChanges` no detectaría cambios).

[RECOMENDACIÓN] Documentar este contrato de rastreo en el propio repositorio o probarlo explícitamente en FASE 5.2 (los tests de integración de escritura lo detectarían).

---

## 3. Mapeo propuesto de entidades a PostgreSQL (Auditoría B)

### 3.1 Entidades y tipos base **[COMPROBADO en el código de Dominio]**

| Entidad (Dominio) | Tabla | PK | Observaciones de mapeo |
|---|---|---|---|
| `Client` | `clients` | `id uuid` | Sin borrado físico (`Deactivate`/`Activate`); `IsActive bool`. |
| `Product` | `products` | `id uuid` | `UnitPrice` es `Money` (VO). Sin SKU, sin stock. |
| `Order` | `orders` | `id uuid` | `OrderNumber` (VO), `Money Total`, snapshots del cliente, `ScheduledDeliveryAt?`, `Status`/`PaymentStatus` (enums), `RowVersion int`. Hijos: `Lines`, `StatusHistory`. **No tiene navegación a `Client`/`Product`/`User`** (solo FKs escalares `ClientId`, `CreatedBy`). |
| `OrderLine` | `order_lines` | `id uuid` | Snapshot inmutable de producto (`ProductId?` nullable, `ProductName`, `UnitPrice`, `Quantity`, `Subtotal`). |
| `OrderStatusHistoryEntry` | `order_status_history` | `id uuid` | Append-only (D-09). |
| `Payment` | `payments` | `id uuid` | Agregado independiente ligado por `OrderId`; `Money Amount`, `Money RefundedTotal`, `RowVersion int`, estado de anulación (`IsVoided`, `VoidedAt?`, `VoidedBy?`, `VoidReason?`). Hijos: `Refunds`. |
| `Refund` | `refunds` | `id uuid` | Append-only, hijo de `Payment` (§18.8: nunca se actualiza ni se borra). |
| `User` | `users` | `id uuid` | `PasswordHash` (PBKDF2), `Role` (enum), `IsActive`. |

Todas las entidades ya tienen **constructor privado sin parámetros** y **setters privados** → materialización por EF compatible sin tocar Dominio. **[COMPROBADO]**

### 3.2 Value objects → columnas **[RECOMENDACIÓN basada en código]**

| VO | Columna | Mecanismo |
|---|---|---|
| `Money` (`readonly record struct` con `decimal Amount`, redondeo a 2 decimales en el ctor) | `numeric(18,2)` | Value converter `Money ↔ decimal` compartido para todas las propiedades (`Total`, `UnitPrice`, `Subtotal`, `Amount`, `RefundedTotal`). El redondeo ya está en el ctor del VO: la BD recibe valores ya normalizados; `numeric(18,2)` con escala exacta 2 impide deriva. |
| `OrderNumber` (`Value` string, formato `ORD-AAAA-NNNNNN`) | `varchar(12)` con CHECK de formato o conversión estricta | Value converter `OrderNumber ↔ string`. La unicidad real la da el índice único (ver §7). |
| Enums (`OrderStatus`, `PaymentStatus`, `PaymentMethod`, `UserRole`) | `text` + `CHECK` (D-08) | `HasConversion<string>()`; valores textuales exactamente los nombres de los enum (el propio `OrderStatus` documenta: "Los valores deben coincidir con el CHECK de la tabla orders"). |
| `DateTimeOffset` (todos los instantes: `RegisteredAt`, `PaidAt`, `VoidedAt`, `RefundedAt`, `ChangedAt`, `ScheduledDeliveryAt`) | `timestamptz` | Npgsql mapea `DateTimeOffset` a `timestamptz` (almacena UTC). El dominio garantiza instantes UTC (`clock.UtcNow`; `Payment.Void` rechaza offsets distintos de cero). |

### 3.3 Relaciones **[RECOMENDACIÓN]**

- `orders → order_lines` (colección privada `_lines`), `orders → order_status_history`, `payments → refunds`: FK `order_id`/`payment_id` `uuid NOT NULL`, cargadas junto con la raíz.
- **Sin navegaciones de ida y vuelta hacia `Client`, `Product`, `User`**: el modelo del dominio usa snapshots + FKs escalares; agregar navegaciones inversas introduciría referencias no usadas por el dominio. Solo se necesita `Include` de los hijos propios de cada agregado.
- `order_lines.product_id` es `uuid NULL` (referencia no bloqueante, puede ser `null` en historial §5.2).
- El dominio **no ejecuta ningún borrado físico** (solo desactivaciones): las FKs pueden configurarse en RESTRICT por seguridad; en la práctica nunca se invocarán borrados.

### 3.4 Índices y restricciones por entidad **[RECOMENDACIÓN]**

| Tabla | Restricción/índice | Motivo (fuente) |
|---|---|---|
| `orders` | **UNIQUE** `order_number` (`UX_orders_order_number`) | Unicidad D-07 (el propio `OrderNumber` lo documenta: "La unicidad se garantiza con índice único en persistencia"). |
| `orders` | Índice `registered_at` | Listado/informes por rango. |
| `orders` | Índice `scheduled_delivery_at` | `CountScheduledDeliveriesAsync`. |
| `orders` | Índice `client_id` | Filtro por cliente. |
| `orders` | `CHECK (total >= 0)`, `CHECK (status ∈ …)`, `CHECK (payment_status ∈ …)` | Invariantes §5.1/D-08. |
| `order_lines` | Índice `order_id` | Carga de líneas por pedido. |
| `order_status_history` | Índice `(order_id, changed_at)` | Auditoría por pedido. |
| `payments` | Índice `order_id` | `ListByOrderIdAsync` (operación financiera en cada caso de uso). |
| `payments` | Índice `paid_at` | Informe de pagos. |
| `payments` | `CHECK (amount > 0)`, `CHECK (method ∈ …)`, `CHECK` de coherencia de anulación (`voided_at/voided_by/void_reason` juntos o todos nulos) | §5.4/§7.1. |
| `refunds` | Índice `payment_id`, Índice `refunded_at` | Cálculo de totales e informe de devoluciones. |
| `refunds` | `CHECK (amount > 0)`, `reason NOT NULL` | §7.1. |
| `clients` | Índice `name` (búsqueda/listado); `phone` sin UNIQUE (no hay regla de unicidad en dominio) | §12.1. |
| `products` | Índice `name` | Listado/búsqueda. |
| `users` | **UNIQUE** `username` | Login por username (D-11/§11). |
| `users` | `CHECK (role ∈ …)` | D-08. |
| Todas | `row_version integer NOT NULL DEFAULT 0` en `orders` y `payments` | Token de concurrencia (§18.8). |

### 3.5 Invariantes de dominio que la persistencia **no debe alterar** **[COMPROBADO]**

- `PaymentStatus` es **derivado** (columna denormalizada mantenida por `ApplyFinancialUpdate` en la misma transacción); nunca se calcula en tiempo de consulta.
- `payment_status` de un pedido cambia únicamente vía `Order.ApplyFinancialUpdate`, que **siempre incrementa `RowVersion`** aunque el valor del estado no cambie.
- Los totales (`Subtotal`, `Total`, `RefundedTotal`) se recalculan en dominio (`OrderCalculator`, `PaymentStatusResolver`): la BD solo los almacena con CHECKs de saneamiento.
- Append-only real: `order_status_history` y `refunds` no tienen rutas de actualización/borrado en el código (ni lo tendrán).

---

## 4. Estrategia de concurrencia (Auditoría C)

### 4.1 Mecanismo actual en el código **[COMPROBADO]**

- `Order.RowVersion` y `Payment.RowVersion`: `int`, setter privado, inicializado en `0`.
- El **dominio ya incrementa** el token en cada mutación relevante:
  - `Order.ChangeStatus` (y `Cancel`): `RowVersion++` + entrada de historial.
  - `Order.ApplyFinancialUpdate`: `RowVersion++` en **toda** operación financiera, aunque `PaymentStatus` no cambie de valor (§18.9).
  - `Payment.Void`: `RowVersion++`.
  - `Payment.RegisterRefund`: `RowVersion++` por devolución.
- Los 3 handlers financieros tocan **ambos** agregados en el mismo `SaveChanges`:
  - `RegisterPaymentHandler`: `payments.AddAsync(payment)` + `order.ApplyFinancialUpdate(active + amount, refunds)`.
  - `VoidPaymentHandler`: `payment.Void(...)` + `order.ApplyFinancialUpdate(active, refunds)` (restando el pago anulado vía `PaymentTotals.Compute`, que excluye `IsVoided`).
  - `RegisterRefundHandler`: `payment.RegisterRefund(...)` + `order.ApplyFinancialUpdate(...)` (las devoluciones incrementan el saldo por cobrar §18.2).

### 4.2 Diseño propuesto para Infrastructure **[RECOMENDACIÓN basada en §18.8/§19.2 de FASE 1]**

1. **Mapeo EF**: `IsConcurrencyToken()` + `ValueGeneratedOnAdd()` en `RowVersion` de `orders` y `payments`. EF emitirá `UPDATE … SET …, row_version = row_version + 1 … WHERE id = @id AND row_version = @original`.
2. **Interceptor de `SaveChanges`** (`SaveChangesInterceptor`):
   - Para cada entrada Modified de `Order`/`Payment`: si `RowVersion.CurrentValue == RowVersion.OriginalValue` (el dominio no lo incrementó en esta sesión) → `CurrentValue = OriginalValue + 1`.
   - Guard: cuando el dominio ya hizo `RowVersion++` (caso normal), `CurrentValue != OriginalValue` y el interceptor **no** vuelve a incrementar (evita doble incremento).
   - `EnsureOrderVersionBump(EntityEntry)` fuerza `IsModified = true` para uniformidad en rutas donde `RowVersion` es el único cambio (llamado desde el interceptor/UnitOfWork según documentación de `IUnitOfWork`); es idempotente.
3. **`DbUpdateConcurrencyException`** → respuesta **HTTP 409** con código de error estable (p. ej. `concurrency.conflict`) vía mapeo en la capa de API (ProblemsDetails ya está habilitado).

### 4.3 Análisis de los escenarios de riesgo **[COMPROBADO — coherencia con el código]**

| Escenario | Protección |
|---|---|
| **Actualización perdida** (dos escrituras simultáneas sobre el mismo pedido/pago) | Ambas incrementan `RowVersion` en memoria partiendo del mismo original; solo una gana el `UPDATE … WHERE row_version = original`; la otra recibe `DbUpdateConcurrencyException` → 409. |
| **Saldos incorrectos** (lectura-cálculo-escritura de totales) | Toda mutación de pagos **también** muta la fila del pedido (`ApplyFinancialUpdate` se invoca en los 3 handlers en el mismo `SaveChanges`). Por eso `Order.RowVersion` actúa como **token de serialización de las operaciones financieras de un pedido**: si una operación concurrente cambió pagos entre nuestra lectura y nuestra escritura, la fila `orders` también cambió → nuestro `UPDATE` falla → 409 → reintento. |
| **Reembolsos que superan el pago original** | Chequeo en dominio (`RefundedTotal + amount > Amount` → excepción) **más** serialización por `Payment.RowVersion`: dos devoluciones concurrentes sobre el mismo pago cargan el mismo `RefundedTotal`; la segunda escritura falla el `WHERE row_version`. |
| **Doble anulación / anulación concurrente con devolución** | Mismo mecanismo por `Payment.RowVersion`; además el dominio rechaza void con devoluciones (`RefundedTotal > 0`) y void sobre pago ya anulado. |
| **Anulación de pedido concurrente con registro de pago** | Ambos incrementan `Order.RowVersion` → serializados; el dominio además prohíbe pagos sobre pedido cancelado (`EnsureCanRegisterPayment`), y el chequeo se re-evalúa en el intento ganador. |
| **Cancelar no toca pagos (D-03)** | `CancelOrderHandler` solo muta `Order` (líneas/historial conservados); no hay escritura en `payments` — verificado en código. |

### 4.4 Saldo pendiente y excedente (D-04) **[COMPROBADO]**

- Fórmulas unificadas en `PaymentStatusResolver` (dominio): `saldo = max(0, total − activos + devoluciones)`, `excedente = max(0, activos − devoluciones − total)`, resolución ordenada `Excedente → Pagado → Parcial → SinPago`.
- `GetOrderBalancesAsync` debe implementar **exactamente** estas fórmulas en SQL sobre pedidos **no cancelados**, excluyendo pagos anulados (`IsVoided = false`) y usando las devoluciones actuales.
- Los sobrepagos **no** se bloquean (D-04 aprobado): se representan como estado `Excedente`.

---

## 5. Estrategia transaccional (Auditoría D)

### 5.1 Límite transaccional actual **[COMPROBADO]**

- **Un solo `SaveChangesAsync` por caso de uso.** Verificado en los 6 handlers mutadores leídos (`CreateOrder`, `CancelOrder`, `ChangeOrderStatus`, `RegisterPayment`, `VoidPayment`, `RegisterRefund`) y documentado en `IUnitOfWork`.
- Cada `SaveChangesAsync` se implementará como **una única transacción EF** que incluye: entidades mutadas + inserts de hijos + comprobación de `RowVersion` (interceptor) + abort con rollback si el chequeo de concurrencia falla.
- No hay ninguna operación que requiera dos `SaveChanges` (no se propone — y está prohibido como solución — dividir en múltiples guardados).

### 5.2 Casos Order + Payment en la misma transacción **[COMPROBADO]**

`RegisterPaymentHandler`, `VoidPaymentHandler` y `RegisterRefundHandler` hacen:

```
lecturas (Order, Payments)  →  mutaciones en memoria  →  UN SaveChangesAsync
```

El insert del `Payment`/`Refund` y la actualización de `orders` (estado financiero + `row_version`) caen en **la misma transacción**: o se persisten ambos o ninguno. No se necesita `BeginTransaction` explícito (una sola llamada `SaveChanges` ya transacciona); un `IDbContextTransaction` manual solo sería necesario si en el futuro hubiera operaciones compuestas por varios guardados (hoy no lo hay).

### 5.3 Secuencia del número de pedido (D-07) **[COMPROBADO + RECOMENDACIÓN]**

- `CreateOrderHandler` llama `orders.GetNextOrderNumberSequenceAsync()` **antes** del `SaveChanges`.
- PostgreSQL `nextval` **no participa en la transacción**: si el `SaveChanges` posterior falla (p. ej. conflicto de concurrencia), la secuencia queda consumida → **hueco** en la numeración (`ORD-2026-000123` sin usar), pero **la unicidad se conserva**.
- [RECOMENDACIÓN] Asumir y documentar huecos como comportamiento aceptado (D-07 exige unicidad, no continuidad). Alternativa (no requerida): recomponer el número tras reintento — innecesaria para el alcance actual.
- [RECOMENDACIÓN] La secuencia debe crearse como `CREATE SEQUENCE` en la migración inicial, con `GetNextOrderNumberSequenceAsync` = `SELECT nextval(...)`.

### 5.4 Seed de datos **[COMPROBADO]**

- D-11 exige usuario admin sembrado; `IUserRepository` **no** tiene `AddAsync` (H-2). El seed deberá ejecutarse **desde Infrastructure** (directamente contra el `DbContext`, p. ej. en el arranque: `Database.Migrate()` + seed idempotente si `users` está vacío), sin tocar contratos de Application.

---

## 6. Diseño de consultas y reportes (Auditoría E)

### 6.1 Contratos y semántica verificados en el código **[COMPROBADO]**

**`ISalesQueries.GetDailyAsync(fromUtc, toUtc)`** — una fila `DailySalesRow` por día calendario en America/Managua dentro de `[fromUtc, toUtc)`, con 6 columnas:

| Columna | Criterio temporal / fuente |
|---|---|
| `OrdersRegistered`, `OrdersRegisteredTotal` | Pedidos **no cancelados** por `registered_at` (§5.6). |
| `OrdersDelivered`, `OrdersDeliveredTotal` | Pedidos **entregados** por la **fecha real de transición a `Entregado`** (fecha de la entrada en `order_status_history` con `to_status = 'Entregado'`), **nunca** `scheduled_delivery_at` (§5.6, requisito explícito). |
| `GrossCollections` | Pagos **activos** (no anulados) por `paid_at`. |
| `Refunds` | Devoluciones por `refunded_at`. |

- Nunca se mezclan criterios en una misma métrica.
- El rango es semiabierto `[from, to)` ya convertido a UTC en el borde de la API (§12.1): los handlers reciben `FromUtc`/`ToUtc` y solo validan `from < to` (`Validation.DateRange`).

**`ISalesQueries.GetOrderBalancesAsync()`** — sin rango: `PendingBalances` y `Excess` sobre pedidos **no cancelados**, con pagos activos y devoluciones actuales (§18.2/§18.1), usando las fórmulas de `PaymentStatusResolver` (§4.4). No hay inventario: "balances" es financiero.

**`IDashboardQueries.CountScheduledDeliveriesAsync`** — conteo por `scheduled_delivery_at ∈ [fromUtc, toUtc)`.

**`IReportQueries`** — 3 informes con **su propio** criterio: pedidos `registered_at` (+ filtros estado/cliente/búsqueda), pagos `paid_at` (+ método/pedido), devoluciones `refunded_at` (+ pago/pedido); todos paginados con sort whitelist (`AllowedSorts` validado en Application: `registeredAt`, `orderNumber`, `total`, … → nunca se interpola input del usuario).

**Composición del dashboard** (`GetDashboardSummaryHandler`): combina `GetDailyAsync` + `GetOrderBalancesAsync` + `CountScheduledDeliveriesAsync` — la persistencia debe exponer los 3 accesos con coherencia de datos.

### 6.2 D-06 (`basis=registered|delivered`, default `registered`) **[COMPROBADO]**

- Ya implementado **en Application** (`SalesBasis`, validación `filter.basis_invalid`, selección de serie en `GetSalesSummaryHandler`, `GetIncomeSeriesHandler`, `GetSalesReportHandler`).
- **La persistencia solo debe poblar ambas series** en `DailySalesRow` (`OrdersRegistered*` y `OrdersDelivered*`); la elección de serie es de Application. No hay nada que implementar en Infrastructure además de respetar los criterios de §6.1.

### 6.3 Requerimientos de implementación SQL **[RECOMENDACIÓN]**

- **Agrupación diaria**: `date_trunc('day', ts AT TIME ZONE 'America/Managua')::date` (Managua no tiene horario de verano: UTC−6 fijo, sin riesgo de DST).
- **Rangos**: `ts >= @from AND ts < @to` en UTC (`timestamptz`).
- **Totales**: `SUM(numeric)` en `numeric` (decimal), nunca `float/double`.
- **Fila de pedidos del informe**: sin join para `client_name` (snapshot en la fila) ni para `payment_status` (columna viva); join `payments → orders` para obtener `order_number` en informes de pagos, y `refunds → payments → orders` para devoluciones.
- **Búsquedas**: `ILIKE`/`to_tsvector` según campo; sort solo desde el whitelist ya validado.
- Los puertos ya reciben UTC y validan rangos en Application: Infrastructure **no** debe re-validar ni convertir zonas; solo aplicar el bucketing de America/Managua donde la fila es un `DateOnly` de día calendario.

---

## 7. Diseño de migraciones y restricciones (Auditoría F) **[RECOMENDACIÓN]**

### 7.1 Estrategia

- **Code-first con EF Core**: modelo en `NinaDbContext` + configuraciones por entidad; migración generada con `dotnet ef migrations add` en FASE 5.2 (prohibido en esta fase).
- Proveedor **Npgsql**: `UseNpgsql(configuration.GetConnectionString("Postgres"))`.
- Historial en `__EFMigrationsHistory` estándar.

### 7.2 Restricciones por tipo de dato

| Concepto | Decisión |
|---|---|
| Estados/métodos/roles | `text` + `CHECK` (D-08), valores = nombres de enum. |
| Moneda | `numeric(18,2)` exacto (escala 2). |
| Instantes | `timestamptz` (UTC). |
| IDs | `uuid`, generado en aplicación (`Guid.NewGuid()` en dominio) → `ValueGeneratedNever()`. |
| `row_version` | `integer NOT NULL DEFAULT 0` + concurrency token. |
| Secuencia de número de pedido | `CREATE SEQUENCE` (nombre p. ej. `orders_order_number_seq`). |
| Borrados | Sin rutas de DELETE en la app; FKs en RESTRICT; opcionalmente `REVOKE DELETE` en tablas append-only (`order_status_history`, `refunds`) como defensa en profundidad [RECOMENDACIÓN]. |

### 7.3 Ejecución en despliegue **[RECOMENDACIÓN]**

- Opción A (recomendada para este tamaño): `db.Database.Migrate()` + seed idempotente en el arranque de la API, tras `depends_on: service_healthy` de Postgres en compose.
- Opción B: paso separado en CI/CD o contenedor init. Decidir en FASE 5.2; ambas compatibles con el compose actual.

---

## 8. Dependencias necesarias y justificación (Auditoría G)

### 8.1 Paquetes a agregar (solo en `Nina.Infrastructure`) **[RECOMENDACIÓN]**

| Paquete | Versión | Justificación |
|---|---|---|
| `Microsoft.EntityFrameworkCore` | 10.0.x (alineada a runtime 10.0.16) | ORM, change tracking, `SaveChangesInterceptor`, `DbUpdateConcurrencyException`. |
| `Npgsql.EntityFrameworkCore.PostgreSQL` | 10.0.x (alineada a EF 10.0.x) | Proveedor PostgreSQL: `timestamptz`, `numeric`, secuencias, `ILIKE`. |
| `Microsoft.EntityFrameworkCore.Relational` | implícito (transitivo) | `IsConcurrencyToken`, migraciones relacionales. |
| `Microsoft.EntityFrameworkCore.Design` (herramienta/CLI) | solo como herramienta `dotnet-ef` o `PrivateAssets` | Generación de migraciones; **no** debe llegar como dependencia de ejecución de `Api`. |

- [RECOMENDACIÓN] Todas las versiones se declaran en `Directory.Packages.props` (CPM ya activo); los `.csproj` solo llevan `<PackageReference Include="..." />` sin versión.
- [RECOMENDACIÓN] Elegir versiones sin avisos `NU1903/NU1904` (misma política de seguridad aplicada al pin de `System.Text.Json`).

### 8.2 Impacto en pruebas de arquitectura **[COMPROBADO]**

- `Domain` sin paquetes → sin cambios.
- `Api` con lista exacta de 3 paquetes → **no** agregar EF a `Api` (los paquetes van solo a `Infrastructure`; `Api` accede vía referencia de proyecto).
- `Infrastructure` solo tiene test de *referencias de proyecto* (ya correctas) → agregarle paquetes **no rompe** ningún test.
- `Application`/`UnitTests` no cambian.

### 8.3 Seguridad y configuración **[COMPROBADO/RECOMENDACIÓN]**

- **Sin secretos en código ni imagen**: la cadena de conexión llega por `ConnectionStrings__Postgres` (compose, ya definido). Desarrollo usa defaults `nina/nina`; **producción debe inyectar `POSTGRES_PASSWORD`/`ConnectionStrings__Postgres` desde fuera** (nunca hardcodear; revisar que `appsettings.json` no incluya contraseñas).
- **Dependencias respetadas**: `Domain` y `Application` no referenciarán EF (contratos ya definidos sin tipos de EF); la implementación vive íntegramente en `Infrastructure`, alineado con los tests de arquitectura y con `D-01`.
- `.dockerignore` ya impide filtrar `bin/`/`obj/` del host a la imagen.
- El interceptor/mapping de 409 no debe filtrar detalles internos de la BD en la respuesta (solo código de error estable).

---

## 9. Riesgos técnicos

### 9.1 Hallazgos comprobados en el código (problemas reales o deudas)

| ID | Hallazgo | Impacto | Acción propuesta |
|---|---|---|---|
| **H-1** | **Repositorios de escritura deben devolver entidades rastreadas.** Todos los handlers mutan lo que cargaron y luego hacen un `SaveChanges`. Implementar `AsNoTracking` rompería la escritura silenciosamente (§2.6). | Crítico (rotura total de casos de uso si se hace mal) | Documentar el requisito + prueba de integración que verifique mutación tras `GetByIdAsync`. |
| **H-2** | **`IUserRepository` sin `AddAsync`**: el seed del admin (D-11) no puede pasar por contratos de Application. | Medio (seed imposible desde Application) | Seed desde Infrastructure en el arranque (§5.4); no tocar contratos. |
| **H-3** | **`Program.cs` no llama `AddApplication()` ni registra Infrastructure ni expone endpoints**: los handlers hoy son inalcanzables desde la API (solo `/health` + OpenAPI). | Medio (estado conocido de FASE 5, pero bloquea cualquier prueba E2E) | Componer `AddApplication()` + `AddInfrastructure()` en FASE 5.2 (etapa de wiring). |
| **H-4** | **Documentación desactualizada**: `fase-4-application-cqrs.md` §6 menciona contratos inexistentes (`ExistsByPhoneAsync`, `ExistsBySkuAsync`, `ListByOrderAsync`, `IUserRepository.AddAsync`) (§2.5). | Bajo (confusión futura) | Corregir el informe o anotar el delta en el informe de FASE 5.2; el código es la fuente de verdad. |
| **H-5** | **Ambigüedad en `CountScheduledDeliveriesAsync`**: el contrato no indica si los pedidos **cancelados** cuentan para el dashboard. | Bajo-médio (KPI del dashboard) | Resolver en FASE 5.2; [RECOMENDACIÓN] excluir `Cancelado` (el dashboard muestra entregas por hacer) y dejar constancia en el informe. |
| **H-6** | **Huecos en la numeración de pedidos** si el `SaveChanges` falla después de consumir la secuencia (§5.3). | Bajo (unicidad conservada) | Aceptar y documentar (D-07 solo exige unicidad). |
| **H-7** | `DateTimeOffset` con `Kind=Local`/offsets no-UTC podrían entrar por puertos de consulta si el borde de API no convierte (la conversión America/Managua→UTC está prevista para la API en FASE 5/6, fuera de estos handlers). | Medio si se descuida en FASE 5.2 | La capa de API (o helper compartido) debe convertir a UTC antes de llamar a los handlers; los tests de integración deben cubrirlo. |

### 9.2 Riesgos de diseño (no son defectos actuales)

| ID | Riesgo | Mitución propuesta |
|---|---|---|
| **R-1** | Doble incremento de `row_version` si el interceptor incrementa cuando el dominio ya incrementó. | Guard `CurrentValue == OriginalValue` (§4.2). |
| **R-2** | `Money`/`OrderNumber` sin converter → error en runtime al modelar. | Converters compartidos + prueba de smoke de `NinaDbContext` (crear modelo) en FASE 5.2. |
| **R-3** | Escala `numeric` distinta de 2 → deriva monetaria. | `numeric(18,2)` exacto + CHECKs. |
| **R-4** | `GetOrderBalancesAsync`/`GetDailyAsync` sin índices → lentitud con datos. | Índices de §3.4; verificar plan con `EXPLAIN` en pruebas. |
| **R-5** | Reintentos de cliente ante 409 sin backoff → cuelgue bajo carga concurrente. | Documentar reintento con backoff en consumidores; el servidor solo responde 409 estable. |
| **R-6** | Proveedor sin política de reintentos transitorios (p. ej. `NpgsqlRetryingExecutionStrategy`). | Aceptable para MVP; anotar como mejora futura. |
| **R-7** | Migración futura rompiendo CHECKs/índices con datos existentes. | Regla de migraciones: solo aditivas tempranas; revisión manual de cada migración. |

---

## 10. Plan de implementación en etapas pequeñas (base de la FASE 5.2)

Cada etapa termina con **build limpio + 289/289 pruebas en verde** antes de pasar a la siguiente.

| Etapa | Contenido | Archivos principales |
|---|---|---|
| **5.2.0 — Dependencias** | Agregar `PackageVersion` de EF Core + Npgsql en `Directory.Packages.props`; `PackageReference` en `Nina.Infrastructure.csproj`; verificar `dotnet-ef` disponible; sin cambios de comportamiento. | `Directory.Packages.props`, `Nina.Infrastructure.csproj` |
| **5.2.1 — Modelo base** | `NinaDbContext` con `DbSet`s; converters (`Money`, `OrderNumber`); enums a `text` + CHECK; keys, precisión, `timestamptz`, FKs de hijos, índices/únicos (§3), `row_version` como concurrency token (§4). Smoke: modelo construye sin errores. | `Persistence/NinaDbContext.cs`, `Persistence/Converters/*`, `Persistence/Configurations/*` |
| **5.2.2 — Concurrencia y transacción** | `SaveChangesInterceptor` con guard de versión (§4.2) + `EnsureOrderVersionBump`; mapeo `DbUpdateConcurrencyException → 409`. Pruebas: conflicto optimista produce 409 y no perdida de actualización. | `Persistence/Interceptors/*`, mapping de excepción (API/Infrastructure) |
| **5.2.3 — Repositorios y UoW** | 5 repositorios (rastreados en rutas de escritura, H-1), `IUnitOfWork` (un `SaveChanges` = una transacción), secuencia `nextval` (D-07), seed idempotente del admin (D-11, H-2), implementación de `IDateTime`/`ICurrentUser` mínimos. | `Repositories/*`, `UnitOfWork.cs`, `Database/DatabaseSeeder.cs`, `DependencyInjection.cs` |
| **5.2.4 — Consultas** | `SalesQueries` (día America/Managua, criterios por métrica, entregados por historial, saldos §4.4), `DashboardQueries` (resolver H-5), `ReportQueries` (3 informes, sorts whitelisted, joins mínimos). | `Queries/SalesQueries.cs`, `Queries/DashboardQueries.cs`, `Queries/ReportQueries.cs` |
| **5.2.5 — Migración y wiring** | Primera migración generada; `AddApplication()` + `AddInfrastructure()` + connection string + `Migrate()`/seed en `Program.cs` (H-3); verificación con `docker compose up` (Postgres + API + `/health`). | `Persistence/Migrations/*`, `src/Nina.Api/Program.cs` |
| **5.2.6 — Verificación** | Tests de integración contra PostgreSQL real (escritura+concurrencia+consultas D-06), suite completa, informe `docs/fase-5.2-persistencia-efcore.md`. | `tests/Nina.IntegrationTests/*`, informe |

---

## 11. Archivos que se modificarían en FASE 5.2

> **Nota:** la FASE 5.1 no modificó ninguno de estos archivos; la lista es la previsión autorizada pendiente de aprobación.

### 11.1 Modificados

| Archivo | Cambio previsto |
|---|---|
| `Directory.Packages.props` | Agregar `PackageVersion` de `Microsoft.EntityFrameworkCore`, `Npgsql.EntityFrameworkCore.PostgreSQL` (y Design si aplica). |
| `src/Nina.Infrastructure/Nina.Infrastructure.csproj` | Agregar `PackageReference` (sin versión, CPM). |
| `src/Nina.Api/Program.cs` | `AddApplication()` + `AddInfrastructure()` + connection string + `Migrate()`/seed + mapping 409/ProblemDetails. |
| `.github/workflows/ci.yml` *(opcional)* | Servicio `postgres` para tests de integración, si se adoptan. |

### 11.2 Nuevos (Infrastructure, salvo indicación)

- `src/Nina.Infrastructure/DependencyInjection.cs` (`AddInfrastructure`)
- `src/Nina.Infrastructure/Persistence/NinaDbContext.cs`
- `src/Nina.Infrastructure/Persistence/Configurations/*.cs` (una por entidad)
- `src/Nina.Infrastructure/Persistence/Converters/MoneyConverter.cs`, `OrderNumberConverter.cs`
- `src/Nina.Infrastructure/Persistence/Interceptors/RowVersionInterceptor.cs`
- `src/Nina.Infrastructure/Persistence/Migrations/*.cs` (generados)
- `src/Nina.Infrastructure/Repositories/ClientRepository.cs`, `ProductRepository.cs`, `OrderRepository.cs`, `PaymentRepository.cs`, `UserRepository.cs`
- `src/Nina.Infrastructure/UnitOfWork.cs`
- `src/Nina.Infrastructure/Queries/SalesQueries.cs`, `DashboardQueries.cs`, `ReportQueries.cs`
- `src/Nina.Infrastructure/Database/DatabaseSeeder.cs`
- `tests/Nina.IntegrationTests/Persistence/*.cs` (pruebas de concurrencia/consultas)
- `docs/fase-5.2-persistencia-efcore.md` (informe de cierre)

### 11.3 NO se modificarían

- `src/Nina.Domain/**` (entidades e invariantes intactos).
- `src/Nina.Application/Abstractions/**` (contratos intactos; H-5 solo se resuelve si se confirma en la revisión que el cambio debe quedar documentado en el contrato — por defecto, decisión de implementación en Infrastructure).
- `Directory.Build.props`, `global.json`, `Dockerfile`, `docker-compose.yml`, `.dockerignore` (ya adecuados; la conexión está preparada).

---

**Estado:** FASE 5.1 completada. **Se detiene aquí: pendiente de revisión y autorización explícita para iniciar FASE 5.2.**
