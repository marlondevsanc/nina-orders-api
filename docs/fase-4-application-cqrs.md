# FASE 4 — Capa de aplicación (CQRS con Mediator)

Estado: **completada** (0 errores, 0 pruebas omitidas). Sin implementación de Infrastructure ni API.

## 1. Arquitectura implementada

- CQRS con `Mediator` (martinothamar v3.0.2): cada caso de uso es un mensaje `ICommand<T>` / `IQuery<T>` con su handler `ICommandHandler<,>` / `IQueryHandler<,>`.
- Registración automática por source generator (`Mediator.SourceGenerator`): `AddApplication()` llama a `AddMediator(o => o.ServiceLifetime = ServiceLifetime.Scoped)` — lifetime **Scoped** (requisito verificado del generator: lanza excepción si no es Scoped).
- Validación de entrada en los propios mensajes mediante `IValidatable` + `ValidationError` + helpers (`EnsureValid`, `RequiredId`, `RequiredText`, `PageRange`, `DateRange`, `DefinedEnum`, `OneOf`).
- Excepciones de aplicación en `Common/Exceptions/AppExceptions.cs`: `AppException` (base, con `Code`) → `ValidationException` (400), `NotFoundException` (404), `AuthenticationException` (401). `DomainException` (dominio) se propaga sin capturar.
- Puertos de persistencia y consulta en `Abstractions/`: repositorios por agregado, `IUnitOfWork.SaveChangesAsync` (una sola llamada por caso de uso) y puertos de lectura (`ISalesQueries`, `IDashboardQueries`, `IReportQueries`). Sin repositorios genéricos, sin EF Core, sin DbContext, sin mapeadores ORM.
- Fechas: rangos semiabiertos `[from, to)` en UTC. La conversión America/Managua → UTC queda documentada para el borde de la API (FASE 5).

## 2. Estructura de módulos

```
src/Nina.Application/
├── ServiceCollectionExtensions.cs        # AddApplication()
├── Abstractions/                         # IUnitOfWork, repos por agregado, puertos de lectura
├── Common/
│   ├── Abstractions/                     # IDateTime, ICurrentUser
│   ├── Exceptions/AppExceptions.cs
│   ├── Financials/PaymentTotals.cs
│   ├── Paging/PagedResult.cs             # + PagingDefaults (20/100)
│   ├── Reporting/ReportPeriodAggregator.cs  # Day/Week/Month ISO
│   └── Validation/Validation.cs
├── Auth/        Commands·Queries·Handlers·Dtos + IPasswordHasher
├── Clients/     Commands·Queries·Handlers·Dtos
├── Products/    Commands·Queries·Handlers·Dtos
├── Orders/      Commands·Queries·Handlers·Dtos
├── Payments/    Commands·Queries·Handlers·Dtos
├── Sales/       Queries·Handlers·Dtos
├── Dashboard/   Queries·Handlers·Dtos
└── Reports/     Queries·Handlers·Dtos
```

87 archivos `.cs` (excluyendo `obj/`/`bin/`).

## 3. Commands y Queries creados

31 mensajes, uno por caso de uso:

| Módulo | Mensajes |
|---|---|
| Auth (2) | `LoginCommand` → `LoginResult` (sin token: JWT es FASE 6); `GetUserByIdQuery` → `UserDto` |
| Clients (5) | `CreateClientCommand`, `UpdateClientCommand`, `DeactivateClientCommand`; `ListClientsQuery`, `GetClientByIdQuery` |
| Products (6) | `CreateProductCommand`, `UpdateProductCommand`, `DeactivateProductCommand`, `ActivateProductCommand`; `ListProductsQuery`, `GetProductByIdQuery` |
| Orders (6) | `CreateOrderCommand`, `ChangeOrderStatusCommand`, `CancelOrderCommand`; `ListOrdersQuery`, `GetOrderByIdQuery`, `GetOrderByNumberQuery` |
| Payments (5) | `RegisterPaymentCommand`, `VoidPaymentCommand`, `RegisterRefundCommand`; `ListOrderPaymentsQuery`, `ListPaymentRefundsQuery` |
| Sales (2) | `GetSalesSummaryQuery`, `GetIncomeSeriesQuery` |
| Dashboard (1) | `GetDashboardSummaryQuery` |
| Reports (4) | `GetSalesReportQuery`, `GetOrdersReportQuery`, `GetPaymentsReportQuery`, `GetRefundsReportQuery` |

**No implementado — `UpdateOrder`**: el dominio no expone un método de mutación aprobado ni campos editables definidos (ver §10).

## 4. Handlers implementados

31 handlers, 1:1 con los mensajes. La pareja mensaje↔handler está verificada en pruebas (`MediatorGenerationTests` comprueba que `Mediator`/`AddApplication` existen y que los 31 tipos tienen handler en la generación).

Flujos transaccionales clave:

- **CreateOrder**: valida líneas → `Order.Create` (dominio) → `orders.AddAsync` → `uow.SaveChangesAsync` (una llamada) → devuelve `OrderDetailDto`.
- **RegisterPayment**: carga orden + pagos activos → `Payment.Create` → `order.WithPayment(totales)` (recálculo + `ApplyFinancialUpdate`, bump de `RowVersion`) → `payments.AddAsync` → un solo `SaveChangesAsync`.
- **VoidPayment / RegisterRefund**: misma estructura; el totales se recalcula en memoria con `PaymentTotals.Compute` antes de persistir.
- **ChangeOrderStatus / CancelOrder**: transiciones exclusivamente vía métodos del dominio (`ChangeStatus`, `Cancel`) + bump de `RowVersion`; sin mutación directa de campos.
- **Queries / Reports**: sin escrituras; consultas a puertos de lectura con whitelist de ordenación y `PagedResult<T>` (§12.1 de FASE 1).

## 5. DTO y validaciones

- DTOs por módulo en `Dtos/`: `ClientDto`, `ProductDto`, `OrderDetailDto`, `OrderLineDto`, `PaymentDto`, `RefundDto`, `SalesSummaryDto`, `IncomePointDto`, `DashboardSummaryDto`, `ReportRow` (ventas/pedidos/pagos/devoluciones), `UserDto`, `LoginResult`, `PagedResult<T>`.
- **FluentValidation NO se usa**: no está en `Directory.Packages.props` y añadir un paquete nuevo sin justificación fuerte queda fuera de alcance. Validación manual con `IValidatable`/`ValidationError` (códigos de error estables).
- Distinción de errores: `ValidationException` (formato de entrada, →400) · `NotFoundException` (recurso, →404) · `AuthenticationException` (credenciales, →401) · `DomainException` (invariante de negocio, →409/422 en FASE 5) · `ConcurrencyException` no está (la detección de `RowVersion` es responsabilidad de Infrastructure en FASE 5).

## 6. Interfaces de repositorios y UnitOfWork

```
IUnitOfWork                 → SaveChangesAsync(ct)          # UNA llamada por caso de uso
IClientRepository           → GetByIdAsync, ListAsync(page…), AddAsync, ExistsByPhoneAsync
IProductRepository          → GetByIdAsync, ListAsync(page…), AddAsync, ExistsBySkuAsync
IOrderRepository            → GetByIdAsync, GetByNumberAsync, GetNextOrderNumberSequenceAsync (D-07), ListAsync, AddAsync
IPaymentRepository          → GetByIdAsync, ListByOrderAsync, ListByOrderAndMethodAsync, AddAsync
IUserRepository             → FindByUsernameAsync, GetByIdAsync, AddAsync
ISalesQueries               → SummaryAsync(from,to), IncomeSeriesAsync(from,to,granularity)
IDashboardQueries           → SummaryAsync(from,to)
IReportQueries              → SalesAsync/OrdersAsync/PaymentsAsync/RefundsAsync(filtros)
```

- Repos **por agregado** (sin `IRepository<T>` genérico) y **sin `UpdateAsync`**: el change tracking queda a cargo de EF en FASE 5.
- Separación respetada: `Order` **no** es dueño de pagos ni devoluciones (FASE 1 §18); los pagos se consultan por puertos propios.
- Sin referencias a EF Core / Npgsql / PostgreSQL en `Nina.Application`.

## 7. Límites transaccionales

| Caso de uso | Lecturas | Escrituras | SaveChanges |
|---|---|---|---|
| CreateOrder | cliente, productos, secuencia | `orders.Add` | 1 |
| RegisterPayment | orden, pagos activos | `payments.Add` + orden (totales/RowVersion) | 1 |
| VoidPayment / RegisterRefund | orden, pago, devoluciones | pago/orden + `orders.Update` implícito | 1 |
| ChangeOrderStatus / CancelOrder | orden | orden (métodos de dominio) | 1 |
| Update/Create/Deactivate (clients/products) | entidad | entidad | 1 |
| Cualquier query | — | — | 0 |

- Concurrencia optimista: `RowVersion` se incrementa en el dominio vía `ApplyFinancialUpdate` (FASE 1 §18.9); la detección del conflicto al guardar es de Infrastructure.
- Número de pedido: `GetNextOrderNumberSequenceAsync` (D-07). Si el guardado falla tras reservar la secuencia, puede haber un hueco (aceptado; documentado).

## 8. Dependencias agregadas y justificación

| Paquete | Versión | Justificación |
|---|---|---|
| `Mediator.Abstractions` | 3.0.2 (centrada en `Directory.Packages.props`) | Contratos `ICommand`/`IQuery`/handlers — decisión D-04 de FASE 1 §13.1 |
| `Mediator.SourceGenerator` | 3.0.2 (`PrivateAssets=all`, `OutputItemType=Analyzer`) | Generación de registro e inyección; privado para no propagar su `Mediator` a los proyectos que referencian Application |

- **No se añadieron**: FluentValidation (§5), AutoMapper/Mapster (mapeo manual en handlers), EF Core (FASE 5), repositorios concretos, paquetes de logging.
- Lifetime: **Scoped** (requisito del generator y coherente con DbContext de FASE 5).

## 9. Pruebas ejecutadas y resultados

| Comando | Resultado |
|---|---|
| `dotnet restore` | OK (avisos NU1903 preexistentes de `System.Text.Json` 11.0.0 en Api/IntegrationTests — ajenos a FASE 4) |
| `dotnet build Nina.sln -c Release` | **0 errores**, 8 avisos = solo NU1903 (paquetes existentes); **0 avisos de compilación** |
| `dotnet test --solution Nina.sln -c Release` | **244/244 correctas, 0 errores, 0 omitidas** (Architecture 11 + Integration 6 + UnitTests 227) |

Nuevas pruebas de FASE 4: **69** en `tests/Nina.UnitTests/Application/`:

- `AuthUseCaseTests` (8): login con hash válido/inválido, usuario no encontrado, usuario desactivado, GetUserById.
- `ClientUseCaseTests` (8): crear/actualizar/desactivar, teléfono duplicado, no encontrado, paginación.
- `ProductUseCaseTests` (7): crear/actualizar/activar/desactivar, SKU duplicado.
- `OrderUseCaseTests` (15): creación con líneas, producto/cliente inactivo o inexistente, líneas vacías, id de cliente inválido, número inválido, cambio de estado/cancelación, totales, GetByNumber/GetById, listado.
- `PaymentUseCaseTests` (16): registro de pago, excedente (D-04), void, refund parcial/total, saldos, listados, una sola llamada de guardado por operación.
- `SalesDashboardReportTests` (11): resumen, serie por granularidad, dashboard, los 4 reportes, rangos semiabiertos y whitelist de orden.
- `MediatorGenerationTests` (4): tipos generados (`Mediator`, `MediatorOptions`), `AddApplication()`/`AddMediator` disponibles, 31 mensajes con handler.

> **Corrección FASE 4.1:** esta lista se corrigió en la auditoría (§9 de `fase-4.1-auditoria-correctiva.md`): el total era correcto (69) pero el desglose por archivo no lo era, y la mención a "stock insuficiente" era falsa — no existe ninguna prueba ni regla de stock/inventario (Nina no tiene inventario, §3 de FASE 1).

Además: 0 avisos xUnit1051 (tokens `TestContext.Current.CancellationToken` en pruebas).

## 10. Decisiones pendientes y limitaciones

| # | Tema | Estado / bloqueo |
|---|---|---|
| 1 | **`UpdateOrder`** | **Bloqueado**: el dominio no tiene método de mutación aprobado ni campos editables definidos. No se implementa hasta que FASE 3 apruebe API de edición (p. ej. `EditLines`). |
| 2 | **D-11 — refresh token** | PENDIENTE: `LoginCommand` devuelve usuario/resultado **sin token**. Renovación de sesión no implementada (JWT es FASE 6). |
| 3 | **D-17 — rol Admin** | PENDIENTE: sin autorización por rol en handlers (el `ICurrentUser` existe, pero no hay reglas de acceso aprobadas). |
| 4 | **D-06 — base de ventas** | PENDIENTE: `GetSalesSummary` expone **ambas** series (bruto y neto) para no decidir por adelantado. |
| 5 | America/Managua → UTC | Documentado: conversión en el borde de la API (FASE 5, §12.1); Application recibe UTC puro. |
| 6 | `IPasswordHasher`, `ICurrentUser`, `IDateTime` | Solo contratos en Application; implementaciones en Infrastructure/FASE 6. |
| 7 | Puertos de lectura (`ISalesQueries`, `IDashboardQueries`, `IReportQueries`) | Implementación en Infrastructure (FASE 5). |
| 8 | `EnsureOrderVersionBump` / detección de conflicto de `RowVersion` | Detección en Infrastructure (FASE 5); el bump ya ocurre en dominio. |
| 9 | Validación | Sin FluentValidation (§5): validadores manuales con códigos estables. |

## 11. Confirmación: no se implementó Infrastructure ni API

- **No** se añadieron: EF Core, `DbContext`, migraciones, tablas, Npgsql, PostgreSQL, repositorios concretos, `Mapster/AutoMapper`.
- **No** se crearon: endpoints, controladores, middleware, JWT, Docker, CI, migraciones.
- **No** se modificó: `Nina.Infrastructure` (proyecto esqueleto de la FASE 2, sin código — ver §6 de `fase-4.1-auditoria-correctiva.md`), `Nina.Api`, contratos, ni la lógica de `Nina.Domain`.
- Cambios limitados a: `src/Nina.Application/**`, `tests/Nina.UnitTests/Application/**`, `Directory.Packages.props` (2 paquetes Mediator) y `src/Nina.Application/Nina.Application.csproj`.
- Suite previa intacta: las 175 pruebas de FASE 3.1 siguen en verde dentro de las 244.

---

Siguiente paso (pendiente de autorización explícita): **FASE 5 — Infrastructure**.
