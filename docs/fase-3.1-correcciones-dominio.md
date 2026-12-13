# FASE 3.1 — Correcciones y cierre del dominio de Nina

> **Repositorio:** `nina-orders-api`
> **Fecha:** 2026-12-12
> **Estado:** Correcciones implementadas, suite en verde. **Espera revisión y autorización del propietario.**
> **Fuentes de verdad:** `docs/fase-1-auditoria-arquitectura.md` (revisión 1.3, leído íntegramente), `docs/fase-3-dominio.md` (leído íntegramente) y las decisiones aprobadas en la tarea (D-18, D-16(ii), D-04), que **prevalecen** sobre todo lo que en la FASE 3 estaba marcado como pendiente.
> **`AGENTS.md`:** se comprobó su existencia antes de tocar código — **no existe** en el repositorio (ni en la raíz ni en subcarpetas), por lo que no había instrucciones adicionales que aplicar.
> **Alcance:** exclusivamente `src/Nina.Domain/`, `tests/Nina.UnitTests/` y este documento. `docs/fase-3-dominio.md` **no** se sobrescribió.

---

## 1. Resumen de las correcciones realizadas

| # | Corrección | Qué cambió |
|---|---|---|
| 1 | **D-18 (opción A): pedidos con total C$0** | Se hacen explícitos en código y pruebas: estado `Pagado`, saldo `0`, sin pago ficticio, líneas/snapshots conservados y **rechazo de totales negativos** (`order.total_negative` en `OrderCalculator.ComputeTotal`) |
| 2 | **D-16(ii): devoluciones en pedidos activos** | Confirmado y ampliado con pruebas: se permite devolver sin cancelar, con motivo obligatorio, límite acumulado por pago, asociación al pago original y recálculo financiero del pedido |
| 3 | **D-04: sobrepagos permitidos** | **Eliminado el bloqueo** `payment.exceeds_pending_balance` de `Order.EnsureCanRegisterPayment`; añadido `Order.GetExcedente(...)`; fórmulas `excedente` y `saldo_pendiente` quedan probadas con importes `Money` |
| 4 | **Bloqueo de productos inactivos** | `Product.EnsureUsableForNewOrder()` invocado desde `OrderLine.Create`; código `product.inactive`; el agregado solo se instancia tras validar **todas** las líneas (sin pedido parcial) |
| 5 | **Trazabilidad de anulaciones** | `Payment.Void(voidedAt, voidedBy, reason)` registra `VoidedAt` (UTC), `VoidedBy` y `VoidReason`; nuevos códigos `payment.voided_by_required` y `payment.voided_at_invalid` |

Nada fuera de este alcance fue tocado: sin persistencia, sin Application, sin endpoints, sin Docker/CI, sin FASE 4.

---

## 2. Decisiones incorporadas

### 2.1 D-18 — Pedidos con total C$0 (opción A aprobada)

Comportamiento ahora **explícito** en código y pruebas:

| Requisito | Implementación | Evidencia |
|---|---|---|
| Se permiten totales exactamente C$0 | `Order.Create` no bloquea `total = 0` (precio `0` permitido en `Product`) | `Create_allows_zero_total_order` |
| Estado financiero `Paid` | Evaluación ordenada `PaymentStatusResolver.Resolve(0,0,0)` → `Pagado` | `Zero_total_order_is_financially_Paid_without_any_payment_D18` |
| No requieren pagos ni pago ficticio de C$0 | `Pagado` y saldo `0` sin ningún registro de pago | `Zero_total_order_has_no_pending_balance_and_no_fictitious_payment` |
| No generan saldo pendiente | `GetSaldoPendiente(0,0) = 0` y `GetExcedente(0,0) = 0` | `Zero_total_order_never_generates_pending_balance_or_requires_a_payment_D18` |
| Conservan líneas y snapshots | Líneas intactas tras crear | `Create_allows_zero_total_order`, `Zero_total_order_…` |
| **No se permiten totales negativos** | `OrderCalculator.ComputeTotal` lanza `order.total_negative` si la suma es negativa | `Negative_totals_are_rejected_D18` |

Los pedidos C$0 siguen rechazando cantidades ≤ 0 y precios negativos en el origen (`order.line_quantity_invalid`, `product.price_negative`), por lo que el único camino a un total negativo sería una violación previa de invariantes; la guarda nueva lo cubre igualmente.

### 2.2 D-16(ii) — Devoluciones en pedidos activos (permitidas)

- `Payment.RegisterRefund` **no** exige que el pedido esté cancelado (nunca lo exigió; ahora queda **probado**).
- Motivo obligatorio y no vacío (`refund.reason_required`), probado con `null`, `""` y `"  "`.
- Acumulado `RefundedTotal + amount ≤ Amount` (`refund.exceeds_payment_amount`), probado con parciales acumuladas.
- Cada devolución queda como fila propia con `PaymentId`, `Amount`, `RefundedAt`, `Reason`, `CreatedBy` — **no** altera `Amount`, `PaidAt`, `Method` ni `IsVoided` del pago original.
- El pedido recalcula estado y saldo con `ApplyFinancialUpdate` (el pedido sigue `Entregado`/`Confirmado`/… sin cambiar de estado).

### 2.3 D-04 — Sobrepagos permitidos y registrados

**Cambio de comportamiento:** `Order.EnsureCanRegisterPayment` ya **no rechaza** pagos por exceder el saldo. Se eliminó la rama `payment.exceeds_pending_balance` (contradecía la decisión aprobada; ver §6 y §10). Se conservan: rechazo en pedidos `Cancelado`, monto > 0 e invariantes de entradas financieras.

**Fórmulas (implementadas en `PaymentStatusResolver`, con importes `Money`/2 decimales):**

```
excedente        = max(0, pagos_activos − devoluciones − total)
                 = max(0, cobro_neto − total)                    → ComputeExcedente / Order.GetExcedente
saldo_pendiente  = max(0, total − pagos_activos + devoluciones)  → ComputeSaldoPendiente / Order.GetSaldoPendiente
payment_status   = evaluación ordenada Excedente → Pagado → Parcial → SinPago
```

- `pagos_activos` excluye pagos anulados (`IsVoided`); `devoluciones` es la suma de `RefundedTotal` de los pagos.
- El excedente **no se elimina ni se convierte en devolución**: queda representado por el estado `Excedente` y por `GetExcedente(...)`.
- El saldo **nunca** es negativo (`Money.Max(Money.Zero, …)`).

---

## 3. Corrección: bloqueo de productos inactivos

1. `Product.EnsureUsableForNewOrder()` (nuevo) lanza `OrderRuleException` con código **`product.inactive`** — misma familia de excepciones que `client.inactive`.
2. Se invoca en `OrderLine.Create(...)` (la lógica que construye las líneas), después de validar producto no nulo y cantidad > 0.
3. `Order.Create` ahora **construye y valida todas las líneas antes de instanciar el agregado**: si una línea es rechazada, no llega a existir un `Order` parcialmente construido.
4. Los pedidos existentes **no** se ven afectados: `OrderLine` es inmutable y copia `product_id`/`product_name`/`unit_price` al crearse; desactivar el producto después solo cambia `Product.IsActive`.
5. Sin consultas a base de datos ni dependencias de infraestructura: la validación vive en el dominio puro.

Pruebas: `Create_with_inactive_product_throws`, `Create_with_mixed_active_and_inactive_products_rejects_the_whole_order`, `Create_with_inactive_product_still_allows_active_products_on_a_new_order`, `Later_product_deactivation_keeps_existing_order_untouched_and_queryable`.

---

## 4. Corrección: trazabilidad completa de anulaciones

`Payment.Void` pasó de `Void(string reason)` a:

```csharp
public void Void(DateTimeOffset voidedAt, Guid voidedBy, string reason)
```

| Requisito | Implementación | Evidencia de prueba |
|---|---|---|
| `VoidedAt` UTC obligatorio | Se valida `voidedAt != default` **y** `voidedAt.Offset == TimeSpan.Zero`; si no, `payment.voided_at_invalid` | `Void_rejects_date_that_is_not_utc`, `Void_rejects_default_date` |
| `VoidedBy` obligatorio | `Guard.RequiredId` → `payment.voided_by_required` (acepta el `Guid` de usuario ya usado en el dominio; no se inventó autenticación) | `Void_rejects_empty_user_id` |
| `VoidReason` obligatorio y no vacío | `Guard.RequiredText` → `payment.void_reason_required` | `Void_requires_a_non_empty_reason` (`null`, `""`, `"  "`) |
| Mecanismo de fecha existente | Se reutiliza `DateTimeOffset` en UTC (decisión de diseño 7 de la FASE 3); **no** se agregó reloj, `IClock` ni dependencia alguna | — |
| Estado `Voided` | `IsVoided == true` (columna `is_voided`, §7.1; el estado del pago se deriva igual que en la FASE 1) | `Void_records_full_traceability_and_keeps_the_row_for_audit` |
| No se anula dos veces | `payment.already_voided` | `Void_twice_throws` |
| No se anula con devoluciones | `payment.has_refunds` (§18.5) | `Void_payment_with_refunds_is_rejected`, `Void_after_full_refund_is_also_rejected` |
| No borra ni altera el registro | `Amount`, `PaidAt`, `Method`, `Reference`, `CreatedBy` intactos; `Refunds` intactos | `Void_records_full_traceability_and_keeps_the_row_for_audit` |
| Disponible para persistencia | Propiedades públicas de solo lectura `VoidedAt` (`DateTimeOffset?`), `VoidedBy` (`Guid?`), `VoidReason` (`string?`) — `null` mientras no hay anulación | `Create_sets_fields_and_starts_active` |
| Sin ASP.NET/EF Core/infraestructura | Solo BCL | `DomainPurityTests` (en verde) |

---

## 5. Archivos modificados

**Dominio (`src/Nina.Domain/`) — 6 archivos:**

| Archivo | Cambio |
|---|---|
| `Products/Product.cs` | Nuevo `EnsureUsableForNewOrder()` → `product.inactive` |
| `Orders/OrderLine.cs` | `Create` valida que el producto esté activo |
| `Orders/Order.cs` | `Create` construye todas las líneas antes de instanciar el agregado; `EnsureCanRegisterPayment` sin bloqueo de sobrepago (D-04); nuevo `GetExcedente(...)` |
| `Orders/OrderCalculator.cs` | `ComputeTotal` rechaza totales negativos (`order.total_negative`, D-18) |
| `Orders/PaymentStatusResolver.cs` | Comentarios/semántica actualizados a D-04 y D-18 aprobados (fórmulas sin cambios) |
| `Payments/Payment.cs` | Nuevas propiedades `VoidedAt`/`VoidedBy`; `Void(voidedAt, voidedBy, reason)` con validaciones |

**Pruebas (`tests/Nina.UnitTests/`) — 4 modificadas + 1 nueva:**

| Archivo | Cambio |
|---|---|
| `Orders/OrderCreationTests.cs` | +5 pruebas (productos inactivos, D-18, desactivación posterior) |
| `Orders/OrderFinancialTests.cs` | +4 netas; 2 pruebas reescritas por D-04 |
| `Payments/PaymentTests.cs` | +5 pruebas (trazabilidad de anulación) |
| `Payments/RefundTests.cs` | +4 pruebas (D-16(ii)); `Void(...)` con nueva firma |
| `Orders/FinancialCoherenceTests.cs` | **Nuevo:** 6 escenarios de coherencia financiera (§7) |

**No modificados:** `Nina.Domain.csproj`, `Nina.UnitTests.csproj`, `Directory.Build.props`, `Directory.Packages.props`, `global.json`, `docs/fase-1-*`, `docs/fase-2*`, `docs/fase-3-dominio.md`, `Nina.Application`, `Nina.Infrastructure`, `Nina.Api` (verificado con `git status`).

---

## 6. Pruebas nuevas y modificadas

### 6.1 Códigos de error

| Código nuevo | Excepción | Uso |
|---|---|---|
| `product.inactive` | `OrderRuleException` | Producto inactivo en línea de pedido nuevo |
| `order.total_negative` | `DomainValidationException` | Total del pedido negativo |
| `payment.voided_by_required` | `DomainValidationException` | Anulación sin usuario |
| `payment.voided_at_invalid` | `DomainValidationException` | Anulación sin fecha UTC válida |

| Código eliminado | Motivo |
|---|---|
| `payment.exceeds_pending_balance` | Contradecía **D-04** (sobrepagos permitidos); la rama se eliminó de `Order.EnsureCanRegisterPayment` y su prueba se reescribió |

### 6.2 Pruebas nuevas (24 netas)

| Archivo | Pruebas nuevas |
|---|---|
| `OrderCreationTests` | `Create_with_inactive_product_throws`, `Create_with_mixed_active_and_inactive_products_rejects_the_whole_order`, `Create_with_inactive_product_still_allows_active_products_on_a_new_order`, `Zero_total_order_is_financially_Paid_without_any_payment_D18`, `Later_product_deactivation_keeps_existing_order_untouched_and_queryable` |
| `OrderFinancialTests` | `Excess_is_recalculated_after_a_refund_D04`, `Refund_can_turn_an_excess_into_a_pending_balance_D04`, `Negative_totals_are_rejected_D18`, `Zero_total_order_never_generates_pending_balance_or_requires_a_payment_D18` |
| `PaymentTests` | `Void_rejects_empty_user_id`, `Void_rejects_date_that_is_not_utc`, `Void_rejects_default_date` (+ `Void_requires_a_non_empty_reason` ahora es teoría con 3 casos; `Create_sets_fields_and_starts_active` ampliado con `VoidedAt`/`VoidedBy`) |
| `RefundTests` | `Refund_on_active_order_is_allowed_and_keeps_the_order_status_D16ii`, `Refund_does_not_modify_the_original_payment_record` (+ `RegisterRefund_requires_a_reason` ahora es teoría con 3 casos) |
| `FinancialCoherenceTests` (nuevo) | `Full_flow_partial_payments_refund_overpayment_and_void_stay_consistent`, `Voided_payments_are_not_counted_as_active_payments`, `Refunds_never_exceed_the_original_payment_amount`, `Canceling_an_order_keeps_payments_and_refunds_intact`, `Zero_total_order_has_no_pending_balance_and_no_fictitious_payment`, `Pending_balance_is_never_negative_even_with_oversized_payments` |

### 6.3 Pruebas modificadas y motivo

| Prueba anterior | Nueva | Motivo |
|---|---|---|
| `Payment_above_pending_balance_is_rejected` | `Payment_above_pending_balance_is_allowed_and_produces_excess_D04` | **D-04 aprobada:** los sobrepagos no se bloquean |
| `Exact_remaining_balance_payment_is_allowed` | `Exact_remaining_balance_and_overshoot_are_both_accepted` | Su segunda mitad rechazaba `700.01` (excedente); D-04 lo permite |
| `Refunds_increase_the_balance_that_can_still_be_collected` (rechazo final) | misma prueba sin el rechazo | El rechazo usaba `payment.exceeds_pending_balance`, eliminado por D-04 |
| `Void_marks_the_payment_and_keeps_the_row_for_audit` | `Void_records_full_traceability_and_keeps_the_row_for_audit` | Firma nueva con usuario/fecha UTC y trazabilidad |
| `Void_without_reason_throws` | `Void_requires_a_non_empty_reason` (teoría) | Cubre `null` además de vacío/blanco (requisito) |
| `Refund_on_payment_of_canceled_order_is_allowed` etc. | se conservan; se añaden las de pedido **activo** | D-16(ii) pide probar ambos casos |

Ninguna prueba se eliminó por incomodidad: todas las modificaciones derivan de decisiones aprobadas (D-04, D-16(ii), trazabilidad de anulación).

### 6.4 Conteo por archivo

| Archivo | FASE 3 | FASE 3.1 | Δ |
|---|---|---|---|
| `Common/MoneyTests.cs` | 9 | 9 | 0 |
| `Clients/ClientTests.cs` | 9 | 9 | 0 |
| `Products/ProductTests.cs` | 8 | 8 | 0 |
| `Users/UserTests.cs` | 9 | 9 | 0 |
| `Orders/OrderNumberTests.cs` | 10 | 10 | 0 |
| `Orders/OrderCreationTests.cs` | 17 | 22 | +5 |
| `Orders/OrderStateMachineTests.cs` | 25 | 25 | 0 |
| `Orders/OrderFinancialTests.cs` | 21 | 25 | +4 |
| `Orders/FinancialCoherenceTests.cs` | — | 6 | +6 |
| `Payments/PaymentTests.cs` | 13 | 18 | +5 |
| `Payments/RefundTests.cs` | 11 | 15 | +4 |
| `DomainPurityTests.cs` | 2 | 2 | 0 |
| **Total UnitTests** | **134** | **158** | **+24** |

---

## 7. Resultado exacto de restore, build y tests

Ejecutados en PowerShell 5.1 desde la raíz del repositorio (idioma de salida del entorno: español):

**1) `dotnet restore Nina.sln`**

```
  Determinando los proyectos que se van a restaurar...
  Todos los proyectos están actualizados para la restauración.
```

**2) `dotnet build Nina.sln -c Release --no-restore`**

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

Tiempo transcurrido 00:00:01.76
```

**3) `dotnet test --solution Nina.sln -c Release`**

```
Ejecutando pruebas desde ...\Nina.ArchitectureTests.dll (net10.0|x64)
Ejecutando pruebas desde ...\Nina.UnitTests.dll (net10.0|x64)
Ejecutando pruebas desde ...\Nina.IntegrationTests.dll (net10.0|x64)
...\Nina.ArchitectureTests.dll (net10.0|x64) correcto (884ms)
...\Nina.UnitTests.dll (net10.0|x64) correcto (922ms)
...\Nina.IntegrationTests.dll (net10.0|x64) correcto (1s 563ms)

Resumen de la serie de pruebas: Correcta!
  total: 175
  error: 0
  correcto: 175
  omitido: 0
  duración: 1s 883ms
```

**4) Pruebas de arquitectura y pureza (incluidas en la suite, ambas en verde)**

- `Nina.ArchitectureTests/ProjectStructureTests` — **11/11 correctas**, incluye `Domain_has_no_project_nor_package_references`.
- `Nina.UnitTests/DomainPurityTests` — **2/2 correctas**: `Nina_Domain_only_references_the_base_class_library` y `Nina_Domain_does_not_reference_ef_core_web_or_mediator` (sin EF Core, Npgsql, ASP.NET, Mediator ni Serilog en `Nina.Domain`).

**Nota veraz del proceso:** la primera ejecución de la suite falló con **3 errores**, todos en mis propias expectativas de prueba (`GetExcedente(Money.Zero, Money.Zero)` donde correspondía `GetExcedente(1200m, …)` / `GetExcedente(1500m, …)`): el método recibe `(pagos_activos, devoluciones)`, no `(total, …)`. Corregidas las aserciones, la suite quedó en **175/175**. **Ninguna regla de dominio se tocó para hacer pasar las pruebas.**

---

## 8. Revisión de coherencia financiera

Verificada en `FinancialCoherenceTests` (y en las pruebas por archivo), con una simulación del cálculo que hará Application (`pagos_activos = Σ no anulados`, `devoluciones = Σ RefundedTotal`):

| # | Requisito | Resultado | Evidencia |
|---|---|---|---|
| 1 | Pagos anulados **no** cuentan como activos | ✅ `Voided` → excluido; estado `Pagado → SinPago`; saldo vuelve a `1000` | `Voided_payments_are_not_counted_as_active_payments` |
| 2 | Devoluciones reducen el cobro neto | ✅ `Pagado → Parcial` tras devolver | `Refunds_reduce_net_charge_and_increase_pending_balance`, flujo completo |
| 3 | Devoluciones ≤ importe original del pago | ✅ `refund.exceeds_payment_amount` por pago, acumulado | `Refunds_never_exceed_the_original_payment_amount` |
| 4 | El excedente se recalcula tras una devolución | ✅ `500 → 100 → 0` con devoluciones crecientes; y `excedente → saldo` al devolver | `Excess_is_recalculated_after_a_refund_D04`, `Refund_can_turn_an_excess_into_a_pending_balance_D04` |
| 5 | El saldo nunca es negativo | ✅ `Money.Max(0, …)` en todas las fórmulas | `Pending_balance_is_never_negative`, `Pending_balance_is_never_negative_even_with_oversized_payments` |
| 6 | Pedidos C$0 sin saldo pendiente | ✅ `Pagado`, saldo `0`, sin pagos | `Zero_total_order_…` (3 pruebas) |
| 7 | Pagos y devoluciones, registros independientes y auditables | ✅ filas propias con `Id`/`PaymentId`/`CreatedBy`; el pago no se modifica al devolver | `Refund_row_is_independent_per_registration`, `Refund_does_not_modify_the_original_payment_record` |
| 8 | Cancelar no borra pagos ni devoluciones | ✅ tras `Cancel`: 1 pago, 1 devolución, importes intactos; `payment_status` sigue calculándose; pagos nuevos rechazados | `Canceling_an_order_keeps_payments_and_refunds_intact` |

**Interacciones cubiertas:** total C$0 · pago parcial · pago completo · sobrepago · devolución parcial · devoluciones acumuladas · pago anulado · pedido cancelado — todas dentro de un mismo flujo en `Full_flow_partial_payments_refund_overpayment_and_void_stay_consistent` (1000 → 600+400 `Pagado` → devolución 200 `Parcial` → pago 300 `Excedente` (100) → anular el de 400 `Parcial` con saldo 300).

**Sin contradicciones nuevas detectadas** que requieran decisión del propietario. Se conservaron intactas: D-03 (cancelar no toca pagos), §18.4/§18.5 (límite de devoluciones y bloqueo de anulación con devoluciones), §18.7 (pedidos cancelados sin saldo ordinario) y §19.2 (touch de `RowVersion` en cada operación financiera).

---

## 9. Dependencias

| Verificación | Resultado |
|---|---|
| `src/Nina.Domain/Nina.Domain.csproj` | **Sin cambios** (sin `PackageReference`, sin `ProjectReference`) |
| `Directory.Packages.props` / `Directory.Build.props` / `global.json` | **Sin cambios** |
| `tests/Nina.UnitTests/Nina.UnitTests.csproj` | **Sin cambios** (xunit.v3 + Shouldly ya fijados) |
| Paquetes NuGet agregados | **Ninguno** |
| Referencias prohibidas en Domain | EF Core, Npgsql, ASP.NET, Mediator, Serilog: **ausentes** (`DomainPurityTests` en verde) |
| Proyectos ajenos modificados | **Ninguno** (`git status` limitado a `src/Nina.Domain` y `tests/Nina.UnitTests`) |

---

## 10. Observaciones pendientes y límites

1. **`docs/fase-3-dominio.md` quedó desactualizado a propósito:** sus §12.1 (D-18), §12.2 (D-16(ii)), §12.3 (D-04) y §12.5 (observaciones 1 y 2: producto inactivo, `voided_by`/`voided_at`) estaban marcadas como pendientes y **ya están resueltas aquí**. La instrucción fue no sobrescribir ese informe, por lo que **este documento prevalece** sobre esas secciones.
2. **Pago sobre un pedido con total C$0:** D-04 no bloquea sobrepagos, por lo que un pago > C$0 sobre un pedido C$0 sería aceptado y dejaría el estado en `Excedente` (así lo documenta `Zero_total_order_never_generates_pending_balance_or_requires_a_payment_D18`). Es una consecuencia derivada de la combinación D-18 + D-04, **no** una decisión tomada aquí. Si el propietario desea prohibirlo, sería una regla nueva de negocio.
3. **Contrato UTC de `VoidedAt`:** se valida `Offset == TimeSpan.Zero` y se rechaza `default`. No existe un reloj/`IClock` en el dominio (y no se introdujo): la fecha la aporta el llamador en UTC, igual que `PaidAt`, `RefundedAt` y `ChangedAt`. La fuente real de la hora (`DateTime.UtcNow`) será de Application/Infrastructure en FASE 5/9.
4. **`VoidedAt`/`VoidedBy` son anulables** (`DateTimeOffset?`/`Guid?`, `null` antes de anular): coincide con `VoidReason` y con las columnas `voided_at`/`voided_by` que la FASE 4 deberá crear (hoy el ER de §6.2 solo listaba `void_reason`; el requisito de trazabilidad añade las dos columnas).
5. **`payment.exceeds_pending_balance` desapareció del catálogo de códigos.** Cualquier mapeo futuro a ProblemDetails no debe incluirlo.
6. **Seguían abiertas y siguen fuera de esta fase** (no se tocaron): D-17 (rol `Admin` para anulaciones/devoluciones), D-06/D-07/D-08/D-09/D-11/D-12/D-14 y el resto de decisiones de fases posteriores. **Ninguna decisión nueva requiere del propietario para cerrar la FASE 3.1.**
7. **Concurrencia (`row_version`, `EnsureOrderVersionBump`):** sin cambios — sigue siendo solo `RowVersion` de dominio; los mecanismos EF son FASE 4.

---

## 11. Tabla de cumplimiento

| Requisito | Estado | Evidencia |
|---|---|---|
| D-18: pedidos de C$0 | ✅ | `OrderCalculator.ComputeTotal` (`order.total_negative`), `PaymentStatusResolver.Resolve(0,0,0)=Pagado`; pruebas `Create_allows_zero_total_order`, `Zero_total_order_is_financially_Paid_without_any_payment_D18`, `Zero_total_order_never_generates_pending_balance_or_requires_a_payment_D18`, `Negative_totals_are_rejected_D18`, `Zero_total_order_has_no_pending_balance_and_no_fictitious_payment` |
| D-16(ii): devoluciones en pedidos activos | ✅ | `Payment.RegisterRefund` sin dependencia del estado del pedido; pruebas `Refund_on_active_order_is_allowed_and_keeps_the_order_status_D16ii`, `Refund_does_not_modify_the_original_payment_record`, `RegisterRefund_requires_a_reason` (teoría 3 casos), `Refunds_never_exceed_the_original_payment_amount` |
| D-04: sobrepagos permitidos y registrados | ✅ | `Order.EnsureCanRegisterPayment` sin bloqueo de saldo; `Order.GetExcedente` + `PaymentStatusResolver.ComputeExcedente/ComputeSaldoPendiente`; pruebas `Payment_above_pending_balance_is_allowed_and_produces_excess_D04`, `Excess_is_recalculated_after_a_refund_D04`, `Refund_can_turn_an_excess_into_a_pending_balance_D04`, `Pending_balance_is_never_negative*` |
| Bloqueo de productos inactivos | ✅ | `Product.EnsureUsableForNewOrder` + `OrderLine.Create` + construcción de líneas previa a instanciar el agregado; pruebas `Create_with_inactive_product_throws`, `Create_with_mixed_active_and_inactive_products_rejects_the_whole_order`, `Later_product_deactivation_keeps_existing_order_untouched_and_queryable` |
| Trazabilidad completa de anulaciones | ✅ | `Payment.Void(voidedAt, voidedBy, reason)` con `VoidedAt`/`VoidedBy`/`VoidReason`; códigos `payment.voided_by_required`, `payment.voided_at_invalid`; pruebas `Void_records_full_traceability_and_keeps_the_row_for_audit`, `Void_rejects_*`, `Void_twice_throws`, `Void_payment_with_refunds_is_rejected` |
| Coherencia financiera | ✅ | `FinancialCoherenceTests` (6 escenarios, §8) + `OrderFinancialTests` (25) |
| Pruebas unitarias | ✅ | `dotnet test --solution Nina.sln -c Release` → **175/175, 0 errores, 0 omitidos** (UnitTests 158 = 134 + 24) |
| Pureza del dominio | ✅ | `DomainPurityTests` 2/2 y `ProjectStructureTests` 11/11 en verde; `Nina.Domain` sin `PackageReference`/`ProjectReference`; build 0 advertencias / 0 errores |

---

## 12. Criterio de finalización

- ✅ Correcciones implementadas (D-18, D-16(ii), D-04, productos inactivos, trazabilidad de anulaciones).
- ✅ Decisiones confirmadas reflejadas en código **y** en pruebas con aserciones concretas.
- ✅ Sin errores de compilación (0 advertencias, 0 errores, Release).
- ✅ Todas las pruebas de la solución en verde (175/175).
- ✅ Informe creado y consistente con el código real.

**Me detengo aquí.** No se inició la FASE 4 ni se realizaron cambios adicionales; quedo a la espera de revisión y autorización explícita para continuar.
