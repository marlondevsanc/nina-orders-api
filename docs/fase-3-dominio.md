# FASE 3 — Dominio (`Nina.Domain`)

> **Repositorio:** `nina-orders-api`
> **Fecha:** 2026-12-05
> **Estado:** Implementación de dominio completa + pruebas de dominio en verde. **Espera aprobación antes de iniciar la FASE 4.**
> **Fuente de verdad:** `docs/fase-1-auditoria-arquitectura.md` (revisión 1.3), leído íntegramente antes de escribir código (§8, §12, §15–§19 especialmente).

---

## 1. Objetivo y alcance

FASE 3 del plan unificado (§16 de la FASE 1): **`Nina.Domain` completo**, sin dependencias externas:

- Agregados `Order` (con líneas) e `Payment` (con `Refund`), más entidades `Client`, `Product` y `User`.
- Snapshots (cliente, dirección, producto, precio histórico), enums, máquina de estados con historial, cálculo de totales y reglas de saldo.
- Pruebas de dominio (xUnit) sobre invariantes, transiciones, totales, snapshots, anulaciones y devoluciones.

**Explícitamente fuera de alcance (no se hizo nada de esto):** persistencia (DbContext, migraciones, repositorios, Unit of Work), capa Application (handlers, CQRS, validadores), endpoints/HTTP, autenticación/JWT, dashboards, informes, SQL, concurrencia a nivel EF (`IsConcurrencyToken`, interceptores) y cualquier commit en Git.

---

## 2. Lectura previa y fuentes consultadas

| Fuente | Uso en esta fase |
|---|---|
| FASE 1 completa (1537 líneas) | §5 (reglas de negocio), §6 (modelo de dominio), §7 (esquema), §8 (arquitectura: `Domain` sin dependencias, servicios `OrderCalculator`/`PaymentStatusResolver`), §11.6 (excepciones → códigos estables), §12 (alcance de endpoints), §15 (D-01…D-18), §16 (criterios de la FASE 3), §17–§19 (fórmulas financieras, `row_version`, evaluación ordenada, D-18) |
| `docs/fase-2-andamiaje.md` y `docs/fase-2.1-correccion-openapi.md` | Estructura de proyectos/convenciones; **no se modificaron** |
| `Nina.Domain.csproj`, `Nina.UnitTests.csproj`, `Directory.Build.props`, `.editorconfig` | Cero paquetes en Domain; xunit.v3 + Shouldly ya disponibles; estilo del repo |
| `tests/Nina.UnitTests/DomainPurityTests.cs` y `tests/Nina.ArchitectureTests/ProjectStructureTests.cs` | Convenciones de aserción y garantías que el dominio debe seguir cumpliendo |

Ninguna decisión de la FASE 1 se modificó aquí; las pendientes se documentan en §12 sin resolverlas en silencio.

---

## 3. Decisiones de diseño del dominio

| # | Decisión | Justificación |
|---|---|---|
| 1 | **Agregados:** `Order` raíz con sus líneas; `Payment` raíz independiente con `Refund` como hijo; relación por `OrderId` | §6.3: responsabilidades y concurrencia separadas; la coherencia cruzada (saldo) se valida en Application dentro de la misma transacción (§5.7) |
| 2 | **Sin setters públicos anémicos:** propiedades con `private set`, mutación solo vía métodos de negocio (`ChangeStatus`, `Void`, `RegisterRefund`…) | Invariantes protegidas en el propio dominio |
| 3 | **Constructores privados + fábricas estáticas** (`Create`): impide instancias inválidas desde fuera y deja el camino listo para el materializador de EF Core (FASE 4) | §9.2; la estrategia EF exacta es FASE 4 (§18.8) |
| 4 | **UUIDs generados en aplicación** (dentro del dominio), no en la base | §7.2: "PK uuid generado en aplicación" |
| 5 | **Servicios de dominio `OrderCalculator` y `PaymentStatusResolver`** como tipos estáticos puros | §8.2 los lista explícitamente; fórmulas testables en aislamiento |
| 6 | **`RowVersion` a nivel de dominio** (int, inicia en 0, se incrementa en cada cambio de estado y en cada operación financiera) | §18.8 (token de concurrencia en `orders` y `payments`) y §19.2 (touch obligatorio en toda operación financiera). El mapeo EF (`IsConcurrencyToken`) es FASE 4 |
| 7 | **Fechas como `DateTimeOffset` en UTC**, sin conversión de zona horaria dentro del dominio | §7.2: persistencia UTC; `America/Managua` se aplica en capas de presentación/consulta (FASE 5+) |
| 8 | **Los identificadores de línea, historial y devolución los genera el agregado padre** (`OrderLine`, `OrderStatusHistoryEntry`, `Refund` con fábricas `internal`) | Solo el agregado crea hijos; no existen rutas alternativas de construcción |
| 9 | **Mensajes de error en español**, códigos en inglés estables (`order.invalid_transition`, …) | Mensajes para humanos; códigos para el contrato de API (§11.6) |

---

## 4. Estructura creada

Solo se crearon archivos bajo `src/Nina.Domain/` y `tests/Nina.UnitTests/`. **24 archivos, 855 líneas** en Domain:

```
src/Nina.Domain/
├── Clients/
│   └── Client.cs
├── Common/
│   ├── DomainException.cs            (base abstracta con Code)
│   ├── DomainValidationException.cs
│   ├── OrderRuleException.cs
│   ├── PaymentRuleException.cs
│   ├── RefundRuleException.cs
│   ├── Guard.cs                      (validaciones internas de entrada)
│   └── Money.cs                      (VO monetario)
├── Orders/
│   ├── Order.cs                      (agregado raíz)
│   ├── OrderLine.cs
│   ├── OrderLineInput.cs
│   ├── OrderNumber.cs                (VO D-07)
│   ├── OrderStatus.cs
│   ├── PaymentStatus.cs
│   ├── OrderStatusHistoryEntry.cs    (D-09)
│   ├── OrderCalculator.cs            (servicio de dominio §8.2)
│   ├── PaymentStatusResolver.cs      (servicio de dominio §8.2)
│   └── InvalidOrderTransitionException.cs
├── Payments/
│   ├── Payment.cs                    (agregado raíz)
│   ├── Refund.cs
│   └── PaymentMethod.cs
├── Products/
│   └── Product.cs
└── Users/
    ├── User.cs
    └── UserRole.cs
```

`Nina.Domain.csproj` **no se modificó** (sin `PackageReference`, sin `ProjectReference`).

---

## 5. Value objects y enums

### 5.1 `Money` (§5.1, D-05)

- Struct inmutable (`readonly record struct`), moneda única NIO — sin campo `currency`.
- Redondeo a **2 decimales** (`MidpointRounding.AwayFromZero`) en toda construcción; conversión implícita desde `decimal` para ergonomía.
- Operadores `+ - * < <= > >=`, `Max`, `Zero`, `From`, signos (`IsPositive`/`IsNegative`/`IsZero`) y `ToString()` con dos decimales invariantes.
- Nunca `float`/`double` en todo el dominio.

### 5.2 `OrderNumber` (D-07)

- Formato `ORD-AAAA-NNNNNN` (ej. `ORD-2026-000123`), validado con regex; `Parse` normaliza a mayúsculas.
- `ForSequence(year, sequence)` compone el correlativo; **la secuencia la aportará la persistencia (FASE 4)** y la unicidad la garantiza `UX_orders_order_number` (índice único, FASE 4). El dominio solo valida formato.

### 5.3 Enums (valores = nombres en BD, D-08 `text + CHECK`)

| Enum | Valores | Fuente |
|---|---|---|
| `OrderStatus` | `Pendiente`, `Confirmado`, `EnPreparacion`, `EnReparto`, `Entregado`, `Cancelado` | §5.3 |
| `PaymentStatus` | `SinPago`, `Parcial`, `Pagado`, `Excedente` | §5.3 |
| `PaymentMethod` | `Efectivo`, `Transferencia`, `Tarjeta` | §10.2/§17.1 (los tres valores documentados; la lista puede crecer cuando el negocio lo requiera) |
| `UserRole` | `Admin`, `Operator` | §11.1 (sin `Viewer`) |

---

## 6. Agregado `Order`

Propiedades (todas con `private set`): `Id`, `OrderNumber`, `ClientId`, `ClientNameSnapshot`, `ClientPhoneSnapshot`, `DeliveryAddressSnapshot`, `RegisteredAt`, `ScheduledDeliveryAt?`, `Status`, `PaymentStatus`, `Total`, `CreatedBy`, `RowVersion`, colecciones `Lines` y `StatusHistory` (solo lectura).

**`Order.Create(...)` valida y calcula en el servidor:**

1. `orderNumber`, `client`, `deliveryAddress` (no vacío — snapshots `NOT NULL`, §7.1), `createdBy` y `lines` obligatorios.
2. **Cliente activo:** `client.EnsureUsableForNewOrder()` → si está inactivo, rechaza con `client.inactive` (§5.2).
3. **Al menos una línea** (`order.at_least_one_line`); cada línea exige producto no nulo y `quantity > 0` (`order.line_quantity_invalid`).
4. Snapshots tomados **en el momento del registro**: nombre/teléfono del cliente, dirección de entrega, y por línea `product_id` + `product_name` + `unit_price` del producto vigente (§5.2).
5. `subtotal_i = unit_price_i × quantity_i`; `total = Σ subtotal_i` vía `OrderCalculator` (§5.1) — **el total nunca se recibe del cliente**.
6. Estado inicial `Pendiente`; `PaymentStatus` inicial con la evaluación ordenada de `PaymentStatusResolver.Resolve(total, 0, 0)` → `SinPago` para totales > 0 y `Pagado` para `total = 0` (§19.3, ver §12 D-18).
7. `RowVersion = 0`; **el historial de estados nace vacío** (la creación no es un cambio de estado).

**Conservación histórica (§5.2):** `Lines` es inmutable tras la creación; un test verifica que actualizar el cliente o cambiar/pre-desactivar el producto después **no modifica** snapshots, precios históricos ni `Total`.

**Reglas financieras sobre el pedido:**

- `EnsureCanRegisterPayment(amount, pagosActivos, devoluciones)` — rechaza pagos en pedidos `Cancelado` (`order.payment_on_canceled`, §18.7), montos no positivos (`payment.amount_not_positive`) y montos que excedan el saldo (`payment.exceeds_pending_balance`, fórmula §18.2, opción **D-04(a)** por defecto).
- `ApplyFinancialUpdate(pagosActivos, devoluciones)` — recalcula `PaymentStatus` con evaluación ordenada y **siempre incrementa `RowVersion`**, aunque el estado no cambie (§19.2 "touch" obligatorio). Valida además: importes no negativos y `devoluciones ≤ pagos_activos` (`order.financial_inputs_invalid`, invariante §5.3).
- `GetSaldoPendiente(pagosActivos, devoluciones)` → `max(0, total − pagos_activos + devoluciones)` (§18.2), nunca negativo.

---

## 7. Máquina de estados

Transiciones centralizadas en `Order.CanTransition(from, to)` / `Order.ChangeStatus(to, changedAt, changedBy, reason)`; una transición inválida lanza `InvalidOrderTransitionException` (`order.invalid_transition`, con `From`/`To`).

| Desde | Permitidos |
|---|---|
| `Pendiente` | `Confirmado`, `Cancelado` |
| `Confirmado` | `EnPreparacion`, `Cancelado` |
| `EnPreparacion` | `EnReparto`, `Cancelado` |
| `EnReparto` | `Entregado`, `Cancelado` (caso excepcional, §5.3) |
| `Entregado` | — (final) |
| `Cancelado` | — (final) |

- **Auto-transiciones rechazadas** (mismo estado → error).
- **Cancelación:** `Cancel(changedAt, changedBy, reason)` exige motivo no vacío (`order.cancel_reason_required`); no toca pagos (D-03); conserva líneas, importes y todo el historial (§5.3–§5.4).
- **Historial (D-09):** cada cambio agrega `OrderStatusHistoryEntry` con `FromStatus`, `ToStatus`, `ChangedAt`, `ChangedBy`, `Reason` (opcional salvo cancelación) y `OrderId`. Nada se borra.
- Cada cambio incrementa `RowVersion`.

---

## 8. Reglas financieras implementadas (§5.3, §5.5, §18, §19)

Todo en `PaymentStatusResolver` (puro) + métodos de `Order`:

| Regla | Fórmula / comportamiento | Fuente |
|---|---|---|
| Cobro neto | `cobro_neto = pagos_activos − devoluciones` | §5.3 |
| Estado del pago | Evaluación **ordenada** `Excedente → Pagado → Parcial → SinPago`; gana la primera que se cumpla | §19.3 |
| `total = 0` y `cobro_neto = 0` | Resultado **`Pagado`** (ambas condiciones ciertas; la ordenada lo desambigua) | §19.3 |
| Saldo pendiente | `max(0, total − pagos_activos + devoluciones)` — las devoluciones **incrementan** el saldo | §18.2 |
| Excedente | `max(0, cobro_neto − total)` (solo existe si D-04(b/c) se aprueba) | §18.11 |
| Devolución | No reduce `total`; tras devolver, el estado se recalcula (`Pagado → Parcial`, p. ej.) | §18.2–§18.3 |
| Touch de concurrencia | Toda operación financiera incrementa `orders.row_version` **aunque `payment_status` no cambie** | §19.2 |
| Pedidos cancelados | Sin pagos nuevos; sus saldos se excluyen de informes (cálculo de informes = FASE 10); el dinero recibido sin devolver es el indicador `por_devolver` | §18.7 |
| Invariantes de entrada | `pagos_activos ≥ 0`, `devoluciones ≥ 0`, `devoluciones ≤ pagos_activos` | §5.3 |

**No se implementó** (por no ser reglas de dominio de esta fase): cálculo de los 5 indicadores de período, `por_devolver` como indicador de informe, y cualquier mecanismo EF de concurrencia.

---

## 9. Agregado `Payment` y `Refund`

### 9.1 `Payment`

Campos: `Id`, `OrderId`, `Amount`, `Method` (propio de cada pago), `PaidAt`, `IsVoided`, `Reference?`, `VoidReason?`, `RefundedTotal`, `CreatedBy`, `RowVersion`, colección `Refunds`.

- **`Create`:** `amount > 0` (`payment.amount_not_positive`), método definido (`payment.method_invalid`), `orderId`/`createdBy` obligatorios; referencia se normaliza (vacío → `null`). Inicia activo, `RefundedTotal = 0`, `RowVersion = 0`.
- **`Void(reason)` — anulación (§5.4):**
  - ya anulado → `payment.already_voided`;
  - `RefundedTotal > 0` → `payment.has_refunds` (**§18.5**: un pago con devoluciones no puede anularse);
  - motivo obligatorio → `payment.void_reason_required`;
  - conserva la fila completa (no se borra nada); incrementa `RowVersion`. Un pago anulado excluye su monto de `pagos_activos` (lo refleja Application al recalcular).
- **`RegisterRefund(amount, refundedAt, reason, createdBy)` — devolución (§5.4):**
  - sobre pago anulado → `refund.on_voided_payment` (§18.5);
  - motivo obligatorio → `refund.reason_required` (`reason NOT NULL`, §7.1);
  - `amount > 0` → `refund.amount_not_positive`;
  - **acumulado `RefundedTotal + amount ≤ Amount`** → si excede, `refund.exceeds_payment_amount` (**D-16(i)/§18.4**: parciales acumulables hasta el monto del pago);
  - crea el `Refund`, suma `RefundedTotal` e incrementa `RowVersion` (§18.8: la serialización de la invariante vive en `payments`).

### 9.2 `Refund`

Entidad append-only: `Id`, `PaymentId`, `Amount`, `RefundedAt`, `Reason`, `CreatedBy`. **Sin `row_version`** (§18.8). Solo `Payment.RegisterRefund` puede crearla (fábrica `internal`).

### 9.3 Reglas transversales (§18.7)

- `Void` y `RegisterRefund` **no revisan el estado del pedido**: sobre un pedido `Cancelado` proceden anulaciones correctivas y devoluciones (tests `Void_on_payment_of_canceled_order_is_allowed_as_corrective_action` y `Refund_on_payment_of_canceled_order_is_allowed`).
- El rechazo de pagos en pedidos cancelados vive en `Order.EnsureCanRegisterPayment` (la composición con el pedido es responsabilidad de Application/FASE 9, dentro de la transacción del UoW, §5.7).
- Roles (`Admin` para anulaciones/devoluciones, **D-17**) **no** se validan en el dominio: es autorización de Application (FASE 5/6/9).

---

## 10. `Client`, `Product` y `User`

| Entidad | Reglas implementadas | Fuente |
|---|---|---|
| `Client` | `name`/`phone` obligatorios (no vacíos, trim); `address`/`notes` opcionales (vacío → `null`); `IsActive` inicia `true`; `Deactivate`/`Activate` (soft delete, sin borrado físico); **`EnsureUsableForNewOrder()`** → `client.inactive` si se intenta usar en un pedido nuevo | §6.1, §7.1, §5.2 |
| `Product` | `name` obligatorio; `unit_price ≥ 0` (`product.price_negative`; el precio **0 sí se permite** — coherente con pedidos gratuitos, D-18); `description` opcional; `IsActive` inicia `true`; `Deactivate`/`Activate`; sin inventario ni costos | §3, §6.1, §7.1 |
| `User` | `name`, `username`, `password_hash` obligatorios; `role` debe estar definida (`user.role_invalid`); `IsActive` inicia `true`; `UpdatePassword` solo acepta hash no vacío (**nunca texto plano**; el hashing PBKDF2 es FASE 6, §11.2); `ChangeRole`, `Deactivate`/`Activate` | §6.1, §11.1–§11.2 |

---

## 11. Excepciones y códigos de error estables

Todas derivan de `DomainException` (con `Code`), para el mapeo a ProblemDetails de §11.6 (400/409/422 en FASE 5):

| Excepción | Código | Disparada por |
|---|---|---|
| `DomainValidationException` | `client.name_required`, `client.phone_required`, `product.name_required`, `product.price_negative`, `user.name_required`, `user.username_required`, `user.password_hash_required`, `user.role_invalid`, `order.number_required`, `order.number_invalid`, `order.client_required`, `order.delivery_address_required`, `order.created_by_required`, `order.changed_by_required`, `order.lines_required`, `order.at_least_one_line`, `order.line_product_required`, `order.line_quantity_invalid`, `order.line_order_id_required`, `order.cancel_reason_required`, `order.financial_inputs_invalid`, `payment.amount_not_positive`, `payment.method_invalid`, `payment.order_id_required`, `payment.created_by_required`, `payment.void_reason_required`, `refund.amount_not_positive`, `refund.reason_required`, `refund.created_by_required` | validación de datos/invariantes |
| `OrderRuleException` | `client.inactive`, `order.payment_on_canceled` | reglas de negocio de pedidos |
| `PaymentRuleException` | `payment.exceeds_pending_balance`, `payment.already_voided`, `payment.has_refunds` | saldo y anulación |
| `RefundRuleException` | `refund.exceeds_payment_amount`, `refund.on_voided_payment` | límites de devolución |
| `InvalidOrderTransitionException` | `order.invalid_transition` (expone `From`/`To`) | máquina de estados |

Los códigos están verificados uno a uno por las pruebas (§13).

---

## 12. Decisiones pendientes y su manejo en esta fase

> Regla aplicada: **no se resolvió ninguna decisión pendiente en silencio**; se implementó solo lo compatible con las opciones abiertas y se documenta el impacto.

### 12.1 D-18 — Pedidos gratuitos (`total = 0`) ⏳ pendiente del propietario

| Opción | Descripción | Estado en el código |
|---|---|---|
| **(a)** (recomendada en §19.3) | Permitir `total = 0` con estado `Pagado` por evaluación ordenada | **Comportamiento técnico implementado:** `PaymentStatusResolver.Resolve` devuelve `Pagado` cuando `cobro_neto = total = 0`; `Order.Create` **no bloquea** totales en 0 (test `Create_allows_zero_total_order` y `Zero_total_with_zero_net_charge_is_Pagado_per_ordered_evaluation`) |
| (b) | Permitir con estado `SinPago` | No implementado (contradice la evaluación ordenada ya definida en §5.3/§19.3) |
| (c) | Prohibir (`total > 0` al crear) | **No implementado** — implementarlo hoy invalidaría (a) y (b); si el propietario elige (c), `Order.Create` ganará una validación `total > 0` en la FASE 8 (impacto acotado: una línea + un `DomainValidationException`) |
| (d) | Nuevo estado `SinCargo` | No implementado (exigiría tocar enum, fórmulas e informes) |

**Impacto en `Order`/`Payment`:** ninguna otra regla quedó bloqueada: los pagos y devoluciones funcionan igual con `total = 0` (el saldo es 0, cualquier pago se rechaza por exceder saldo). **La decisión sigue explícitamente pendiente.**

### 12.2 D-16(ii) — Devoluciones en pedidos no cancelados ⏳ pendiente de confirmación

Propuesta **(y)** de §18.6 **aplicada**: `RegisterRefund` no exige cancelar el pedido; solo exige motivo no vacío (`refund.reason_required`). Salvaguarda de rol `Admin` → FASE 9 (D-17). Si el propietario eligiera (x) "solo al cancelar", el cambio sería acotar `RegisterRefund` con una validación de estado — hoy no se bloquea el resto de reglas.

### 12.3 D-04 — Sobrepago ⏳ pendiente (antes de FASE 9)

Se implementó la opción **(a) por defecto de §15**: `EnsureCanRegisterPayment` **rechaza** pagos que excedan el saldo (`payment.exceeds_pending_balance`). El estado `Excedente` es alcanzable vía `ApplyFinancialUpdate` (definición §19.3) pero, con (a), nunca debería producirse. Si se aprueba (b)/(c), no habrá que tocar el bloqueo, solo informes (`excedente` ya está calculado en `PaymentStatusResolver.ComputeExcedente`).

### 12.4 Otras decisiones

| Decisión | Tratamiento |
|---|---|
| **D-07** (número de pedido) | Formato implementado (`ORD-AAAA-NNNNNN`); generación de secuencia y unicidad → FASE 4 (índice único) |
| **D-09** (historial de estados) | Implementado en dominio; tabla `order_status_history` → FASE 4 |
| **D-17** (rol para anulaciones/devoluciones) | No en el dominio → FASE 5/6/9 |
| **§19.2/§18.8** (concurrencia optimista) | **Solo requisitos documentados + `RowVersion` de dominio**; sin `EnsureOrderVersionBump`, sin `IsConcurrencyToken`, sin interceptores (eso es FASE 4) |

### 12.5 Observaciones abiertas (no inventadas, no implementadas)

1. **Producto inactivo en pedidos nuevos:** la FASE 1 solo exige el bloqueo para **clientes** inactivos; no se bloquea `Product` inactivo en nuevas líneas (los snapshots ya lo protegen). Confirmar si se desea la misma regla.
2. **`voided_by`/`voided_at`:** §5.4 pide "quién, cuándo, por qué" en anulaciones, pero el ER §6.2 solo define `void_reason`. El dominio guarda el motivo; **quién/cuándo de la anulación queda pendiente de decisión** (recomendación: añadir `voided_by` y `voided_at` en FASE 4). Las devoluciones sí tienen `created_by` y `refunded_at`.
3. **`scheduled_delivery_at` nullable:** §7.1 no lo marca `NOT NULL`; se modeló como anulable (`null` = sin horario programado). Si el negocio lo exige obligatorio, es un cambio de una validación en `Order.Create`.
4. **`PaymentMethod`:** solo los tres valores documentados (`Efectivo`, `Transferencia`, `Tarjeta`); ampliar el enum es añadir un valor + su `CHECK` cuando el negocio lo pida.

---

## 13. Pruebas de dominio (132 nuevas, todas con aserciones concretas)

Proyecto `tests/Nina.UnitTests` (xunit.v3 + Shouldly, sin paquetes nuevos). **Desglose por archivo (pruebas ejecutadas, con teorías expandidas):**

| Archivo | Pruebas | Cobertura principal |
|---|---|---|
| `Common/MoneyTests.cs` | 9 | redondeo 2 decimales (AwayFromZero), aritmética, comparaciones, `Max`, igualdad, `ToString`, multiplicación |
| `Clients/ClientTests.cs` | 9 | creación/trim, nombre/teléfono vacíos → código exacto, desactivar/reactivar, `client.inactive` |
| `Products/ProductTests.cs` | 8 | precio ≥ 0 (negativo rechazado, **0 permitido**), trim, actualización, activación |
| `Users/UserTests.cs` | 9 | campos, username/hash/rol inválidos, `UpdatePassword`, roles, activación |
| `Orders/OrderNumberTests.cs` | 10 | formato, normalización, `null`/inválido → `order.number_invalid`, `ForSequence` rangos |
| `Orders/OrderCreationTests.cs` | 17 | **totales = Σ (qty × precio)**, snapshots de cliente/producto/dirección, línea sin producto/cantidad ≤ 0, sin líneas, cliente inactivo, `total = 0` permitido, inmutabilidad de snapshots ante cambios posteriores, IDs distintos |
| `Orders/OrderStateMachineTests.cs` | 25 | las 4 rutas válidas, cancelación desde los 4 estados no finales con motivo, 7 transiciones inválidas + auto-transición, `Entregado`/`Cancelado` finales, motivo obligatorio, `RowVersion` + historial encadenado, `CanTransition` completa |
| `Orders/OrderFinancialTests.cs` | 21 | `SinPago`/`Parcial`/`Pagado`/`Excedente`, devolución que sube saldo, `total = 0 → Pagado`, touch de `RowVersion` sin cambio de estado, entradas negativas/devoluciones > pagos rechazadas, pagos dentro/fuera de saldo, pago exacto, pago en cancelado rechazado, saldo ≥ 0, fórmulas del resolver |
| `Payments/PaymentTests.cs` | 13 | campos, monto ≤ 0, método/`orderId`/`createdBy` inválidos, métodos distintos por pago, anulación (doble anulación, sin motivo, **con devoluciones rechazada**, tras devolución total) |
| `Payments/RefundTests.cs` | 11 | campos del refund, acumulación hasta el monto, exceso rechazado, monto/motivo/autor, sobre pago anulado, devolución **y** anulación en pedido cancelado permitidas (§18.7) |
| `DomainPurityTests.cs` (FASE 2) | 2 | Domain solo referencia BCL; sin EF/Npgsql/ASP.NET/Mediator/Serilog |
| **Total UnitTests** | **134** | |

Más los tests preexistentes sin cambios: **ArchitectureTests 11 + IntegrationTests 6**.

**Suite completa: 151 pruebas — 151 correctas, 0 errores, 0 omitidas** (las 19 pruebas de la FASE 2 siguen verdes).

---

## 14. Dependencias añadidas: **cero**

| Verificación | Resultado |
|---|---|
| `src/Nina.Domain/Nina.Domain.csproj` | **Sin cambios**: sin `PackageReference`, sin `ProjectReference` |
| `Directory.Packages.props` / `Directory.Build.props` / `global.json` | **Sin cambios** |
| `tests/Nina.UnitTests/Nina.UnitTests.csproj` | **Sin cambios** (usa xunit.v3 + Shouldly ya fijados en FASE 2) |
| Referencias de `Nina.Domain.dll` | Solo BCL (`System.*`) — verificado por `DomainPurityTests` en verde |
| Prohibidos en Domain | EF Core, Npgsql, ASP.NET, Mediator, Serilog, FluentValidation: **ausentes** (test `Nina_Domain_does_not_reference_ef_core_web_or_mediator` en verde) |

---

## 15. Comandos de validación ejecutados — resultados reales

Ejecutados en orden, en PowerShell 5.1, desde la raíz del repositorio:

**1) `dotnet restore Nina.sln`**

```
  Determinando los proyectos que se van a restaurar...
  Todos los proyectos están actualizados para la restauración.
```

**2) `dotnet build Nina.sln -c Release --no-restore`**

```
Compilación correcta.
    0 Advertencia(s)
    0 Errores

Tiempo transcurrido 00:00:01.46
```

**3) `dotnet test --solution Nina.sln -c Release`**

```
C:\...\Nina.ArchitectureTests.dll (net10.0|x64) correcto (864ms)
C:\...\Nina.UnitTests.dll (net10.0|x64) correcto (855ms)
C:\...\Nina.IntegrationTests.dll (net10.0|x64) correcto (1s 432ms)

Resumen de la serie de pruebas: Correcta!
  total: 151
  error: 0
  correcto: 151
  omitido: 0
  duración: 1s 729ms
```

Notas veraces del proceso:

- Hubo 2 iteraciones de corrección durante el desarrollo, ambas **en expectativas de test**, no en reglas de dominio: (i) `2 × 150.25` esperaba `450.75` y es `300.50`; (ii) un helper `??` enmascaraba el `null` probado en `Create_with_null_order_number_throws`. Tras corregir los tests: verde.
- Durante la fase también se corrigió un `using Nina.Domain.Products` faltante (2 errores CS0246) — resuelto antes de escribir las pruebas.
- **No se modificó ningún archivo fuera de `src/Nina.Domain/` y `tests/Nina.UnitTests/`**; los informes FASE 1, FASE 2 y FASE 2.1 no se tocaron.

---

## 16. Restricciones cumplidas, alcance NO realizado y siguiente paso

### Restricciones cumplidas

- ✅ Dominio completo: `Order` (+líneas/snapshots/historial), `Payment` (+`Refund`), `Client`, `Product`, `User`, enums, VOs, máquina de estados, cálculo de totales, reglas de saldo.
- ✅ **Cero dependencias** en `Nina.Domain` (ni paquetes ni proyectos); sin EF/HTTP/Mediator/Serilog (tests de pureza y arquitectura en verde).
- ✅ Invariantes protegidas con constructores privados, fábricas y métodos de negocio (sin setters públicos).
- ✅ Fórmulas financieras de §5.3/§5.5/§18/§19 implementadas y testeadas; `decimal`/NIO en todo; fechas UTC.
- ✅ Decisiones pendientes (D-18, D-16(ii), D-04, D-17…) documentadas sin resolver en silencio (§12).
- ✅ Concurrencia: solo `RowVersion` de dominio y touch §19.2; **cero mecanismos EF**.
- ✅ Pruebas organizadas por módulo con aserciones concretas (códigos de error, importes, estados); 132 nuevas; las 19 previas siguen verdes; **151/151**.
- ✅ `dotnet restore` + `dotnet build -c Release --no-restore` (0 advertencias) + `dotnet test --solution -c Release` ejecutados y reportados con salida real (§15).
- ✅ Solo se modificaron `Nina.Domain` y `Nina.UnitTests`; informes previos intactos.

### Alcance NO realizado (a propósito)

- ❌ Nada de FASE 4: sin `DbContext`, configuraciones, migraciones, repositorios, Unit of Work, seed ni esquema PostgreSQL.
- ❌ Sin Application, endpoints, JWT, informes, dashboards ni SQL.
- ❌ Sin commits en Git (todo sigue sin confirmar, igual que al inicio).
- ❌ Sin resolución de D-18/D-16(ii)/D-04/D-17 ni de las observaciones de §12.5.

### Siguiente paso

**Detenerse aquí y esperar la revisión/aprobación del propietario.** La FASE 4 (persistencia) no se inicia hasta que esta fase esté aprobada.
