# FASE 1 — Auditoría inicial y definición arquitectónica de Nina

> **Repositorio:** `nina-orders-api`
> **Fecha:** 2026-12-04 (revisión técnica 1.3 incorporada)
> **Estado:** Informe de auditoría y diseño. Sin implementación.
> **Requiere aprobación antes de iniciar la FASE 2.**
>
> **Revisión 1.1:** documento actualizado según observaciones de la revisión técnica (métodos de pago, cancelaciones/anulaciones/devoluciones, agregado Payment, snapshot de cliente, Strategy, informes, moneda/fechas, auth, plan de 10 fases). Detalle en §17.
> **Revisión 1.2:** correcciones de consistencia financiera y transaccional (fórmula unificada de saldo, `payment_status` tras devolución, límite de devoluciones acumuladas, bloqueo de anulación con devoluciones, devoluciones en pedidos no cancelados, comportamiento financiero de pedidos cancelados, `row_version` dominio/tablas/EF, operaciones transaccionales y resistentes a concurrencia). Detalle en §18.
> **Revisión 1.3:** corrección final de concurrencia optimista en operaciones financieras (participación explícita de `orders.row_version` aunque `payment_status` no cambie, pruebas de integración de concurrencia, caso `total = 0`). Detalle en §19.

---

## 1. Estado inicial del repositorio

### 1.1 Hallazgo principal

El repositorio está **vacío**. No existe ningún archivo fuera de `.git`. No hay commits (la rama `main` no tiene ningún commit), por lo que **no hay implementación previa que reutilizar ni documentación existente que sobrescribir**.

### 1.2 Inventario real

| Elemento | Estado detectado |
|---|---|
| Archivos fuente (`.cs`, `.csproj`, `.sln`) | **No existen** |
| Solución / proyectos .NET | **No existen** |
| `global.json`, `Directory.Build.props`, `nuget.config` | **No existen** |
| Docker (`Dockerfile`, `docker-compose`) | **No existen** |
| Configuración de base de datos | **No existe** en el repo |
| Pruebas | **No existen** |
| Documentación | **No existe** (esta carpeta `docs/` es la primera) |
| CI/CD (GitHub Actions u otro) | **No existe** |
| `.gitignore`, `.editorconfig`, `README` | **No existen** |
| Rama `main` | Existe localmente, **sin commits** |
| Remoto `origin` | `https://github.com/marlondevsanc/nina-orders-api.git` configurado; `git ls-remote` no retornó refs (remoto vacío o sin acceso reportado) |

### 1.3 Conclusión de la auditoría

- **Qué existe y se conserva:** únicamente la inicialización de Git con el remoto configurado. Nada más.
- **Qué se recomienda conservar:** el remoto `origin` y la rama `main` como rama por defecto.
- **Qué deberá construirse:** la totalidad del backend, la estructura de proyectos, la infraestructura (Docker/CI), la documentación técnica y las pruebas. No hay riesgo de pérdida de trabajo previo.

---

## 2. Tecnologías y versiones detectadas

### 2.1 Entorno de desarrollo (máquina local)

| Componente | Versión detectada | Observación |
|---|---|---|
| Sistema operativo | Windows 11 Pro Education (NT 10.0.26300) | |
| .NET SDK | **8.0.404** (único instalado) | **No hay SDK de .NET 10 instalado** |
| .NET Runtimes | Microsoft.NETCore.App / AspNetCore.App **8.0.11** | |
| Workloads .NET | Ninguno instalado | |
| NuGet | Origen `nuget.org` habilitado | Sin `nuget.config` propio |
| Docker CLI | **29.9.2** (build a82e528) | **El daemon no está corriendo** (Docker Desktop detenido) |
| PostgreSQL | **PostgreSQL 16** (servicio Windows `postgresql-x64-16`) | **En ejecución**, puerto **5432** accesible; binarios en `C:\Program Files\PostgreSQL\16\bin` |
| Node.js / npm | 20.14.0 | No requerido por el backend; disponible |
| Python | Presente (0.0.0 en PATH) | No requerido |

### 2.2 Incompatibilidad crítica detectada

El proyecto está enmarcado en **.NET 10**, pero la máquina solo tiene el **SDK 8.0.404**. Compilar un proyecto `net10.0` requiere instalar el SDK de .NET 10. Esto **no se hizo en esta fase** (restricción: no instalar dependencias) y debe resolverse en la FASE 2.

### 2.3 Versiones objetivo verificadas (compatibilidad)

Verificadas en NuGet / documentación oficial a la fecha del informe:

| Paquete | Última versión estable verificada | Compatibilidad con .NET 10 |
|---|---|---|
| .NET SDK / runtime | **10.0.x** (LTS, lanzado 11 nov 2025; soporte hasta **nov 2028**) | — (requiere instalación del SDK) |
| Entity Framework Core | **10.0.x** (alignado con .NET 10, soporte hasta nov 2028) | ✅ EF10 requiere .NET 10 SDK/runtime |
| Npgsql.EntityFrameworkCore.PostgreSQL | **10.0.x** (publicado en nuget.org desde nov 2025) | ✅ |
| FluentValidation | **12.2.0** (targets net8.0+; docs: "soporta .NET 8 y superior, incluido .NET 10") | ✅ |
| FluentValidation.DependencyInjectionExtensions | 12.x | ✅ |
| FluentValidation.AspNetCore | **11.3.1 — DEPRECADO** (repo sin mantenimiento) | ⚠️ No usar; ver §13 |
| Serilog.AspNetCore | **11.0.0** (publicado 18 nov 2026, target net10.0) | ✅ |
| Serilog | 4.4.x | ✅ |
| Microsoft.AspNetCore.Authentication.JwtBearer | 10.0.x | ✅ |
| Microsoft.AspNetCore.OpenApi | 10.0.x (OpenAPI **3.1** por defecto en .NET 10) | ✅ |
| Scalar.AspNetCore (UI OpenAPI) | 3.x para .NET 10 (2.x para .NET 8/9) | ✅ |
| xUnit | **xunit.v3 4.0.3** (targets .NET 8+, soporta .NET 10) | ✅ |
| MediatR | 14.x — **licencia dual RPL-1.5 / comercial desde v13** (jul 2025) | ⚠️ Requiere decisión (§15) |
| Testcontainers.PostgreSql | 4.x | ✅ |

### 2.4 Notas sobre el stack OpenAPI/Swagger

- Desde **.NET 9**, la plantilla `webapi` **ya no incluye Swashbuckle**; el generador oficial es `Microsoft.AspNetCore.OpenApi` (endpoint `/openapi/v1.json`).
- La UI interactiva se agrega aparte: **Swagger UI** (`Swashbuckle.AspNetCore.SwaggerUI` apuntando al documento) o **Scalar** (`Scalar.AspNetCore` 3.x para .NET 10).
- El requisito del proyecto menciona "Swagger/OpenAPI": se cumplirá con **OpenAPI 3.1 + una UI**; la elección de la UI es una decisión pendiente (§15).

---

## 3. Alcance funcional

Nina es un sistema web **backend** para administrar pedidos de comida por encargo. El alcance de esta fase (auditoría) define el alcance total que el backend debe cubrir:

**Incluido:**
- Registro y consulta de **clientes** (nombre, teléfono, dirección).
- Catálogo de **productos** con precio de venta vigente.
- Registro de **pedidos** con: snapshot del cliente (`client_name_snapshot`, `client_phone_snapshot`), `delivery_address_snapshot`, fecha/hora de registro, fecha/hora programada de entrega, productos solicitados, cantidades, **precios unitarios históricos**, importe total, estado del pago, estado del pedido. *(El método de pago **no** pertenece al pedido: pertenece a cada registro de pago.)*
- **Pagos** (parciales, completos, con método propio por cada pago), **anulación** de pagos incorrectos, **devoluciones** de dinero recibido y saldos pendientes.
- **Ventas e ingresos**: distinción entre venta registrada, cobros brutos, devoluciones e ingresos netos.
- **Dashboard** de resumen operativo.
- **Informes** con filtros de fechas, paginación y ordenamiento.

**Excluido explícitamente:**
- Inventario / stock.
- Costos de producción.
- Gastos operativos.
- Contabilidad de costos.
- Módulo de compras/proveedores.

---

## 4. Módulos

| # | Módulo | Responsabilidad | Fase (plan unificado §16) |
|---|---|---|---|
| M0 | **Application/API base** | Pipeline CQRS, behaviors, contratos de error, paginación, OpenAPI completo | Fase 5 |
| M1 | **Autenticación/Usuarios** | Login JWT, usuarios y roles (requerido para proteger todo lo demás) | Fase 6 |
| M2 | **Clientes** | CRUD de clientes, búsqueda por nombre/teléfono | Fase 7 |
| M3 | **Productos** | CRUD de productos, precio vigente, activación/desactivación | Fase 7 |
| M4 | **Pedidos** | Creación/edición controlada, cálculo automático, máquina de estados, cancelaciones, snapshots | Fase 8 |
| M5 | **Pagos** | Pagos parciales/completos con método propio, anulaciones, devoluciones, saldo pendiente | Fase 9 |
| M6 | **Ventas e ingresos** | Series de ventas, cobros brutos, devoluciones e ingresos netos por período | Fase 10 |
| M7 | **Dashboard** | KPIs del día/período (pedidos, pendientes por cobrar, entregas programadas) | Fase 10 |
| M8 | **Informes** | Reportes tabulares con filtros de fecha, paginación y orden | Fase 10 |

```mermaid
graph LR
    subgraph Nina Backend
        M1[M1 Auth/Usuarios]
        M2[M2 Clientes]
        M3[M3 Productos]
        M4[M4 Pedidos]
        M5[M5 Pagos]
        M6[M6 Ventas e Ingresos]
        M7[M7 Dashboard]
        M8[M8 Informes]
    end
    M1 --> M2 & M3 & M4 & M5
    M2 --> M4
    M3 --> M4
    M4 --> M5
    M4 --> M6
    M5 --> M6
    M4 & M5 --> M7
    M4 & M5 --> M8
```

---

## 5. Reglas de negocio

### 5.1 Cálculo automático de pedidos

- El **importe total del pedido se calcula en el servidor** (nunca se confía en el total enviado por el cliente).
- `total = Σ (cantidad_i × precio_unitario_i)` sobre las líneas del pedido.
- El precio unitario de cada línea se toma **del producto vigente al momento de crear el pedido**.
- **Moneda única: NIO** (código ISO `NIO`, presentación `C$`). Redondeo a **2 decimales**, con `decimal` en C# y `numeric(12,2)` en PostgreSQL. Nunca `float`/`double`. Sin campo de moneda por registro (decisión D-05 resuelta, ver §17).

### 5.2 Conservación histórica de precios y snapshot del cliente

- Cada línea de pedido almacena **snapshot** de: `product_name`, `unit_price` en el momento del registro.
- Si el precio del producto cambia después, **los pedidos existentes no cambian**.
- Si un producto se desactiva/elimina, los pedidos históricos conservan nombre y precio en la línea (el `product_id` puede quedar como referencia no bloqueante).
- El pedido almacena además **snapshot del cliente** en el momento del registro:
  - `client_name_snapshot`
  - `client_phone_snapshot`
  - `delivery_address_snapshot`
- **Los cambios posteriores del cliente no modifican la información histórica de los pedidos existentes** (ni nombre, ni teléfono, ni dirección de entrega ya registrada).

### 5.3 Gestión de estados

**Estado del pedido (`order_status`):**

```mermaid
stateDiagram-v2
    [*] --> Pendiente: registrar pedido
    Pendiente --> Confirmado: confirmar
    Pendiente --> Cancelado: cancelar
    Confirmado --> EnPreparacion: iniciar preparación
    Confirmado --> Cancelado: cancelar
    EnPreparacion --> EnReparto: salir a entregar
    EnPreparacion --> Cancelado: cancelar
    EnReparto --> Entregado: entregar
    EnReparto --> Cancelado: cancelar (caso excepcional)
    Entregado --> [*]
    Cancelado --> [*]
```

| Estado | Significado |
|---|---|
| `Pendiente` | Registrado, aún no confirmado |
| `Confirmado` | Aceptado, en cola de preparación |
| `EnPreparacion` | En cocina/preparación |
| `EnReparto` | En camino a la entrega |
| `Entregado` | Entregado al cliente (estado final exitoso) |
| `Cancelado` | Cancelado (estado final) |

- Las transiciones se validan en el dominio (máquina de estados); una transición inválida es un error de negocio (`409 Conflict` o `422`).
- **Cancelación del pedido:** permitida desde cualquier estado no final (`Pendiente`, `Confirmado`, `EnPreparacion`, `EnReparto` a criterio del negocio — ver D-03). Un pedido cancelado conserva sus líneas, importes y **todos sus pagos y devoluciones registrados** (trazabilidad); no se borra nada.

**Estado del pago (`payment_status`):** derivado del **cobro neto** del pedido (pagos activos menos devoluciones acumuladas). Definición unificada (revisión 1.2, §18.3):

- `pagos_activos = Σ amount` de pagos con `is_voided = false`
- `devoluciones = Σ amount` de devoluciones de esos pagos (invariante: acumulado ≤ monto del pago — §18.4)
- `cobro_neto = pagos_activos − devoluciones` (siempre ≥ 0 por la invariante anterior)

| Estado | Condición |
|---|---|
| `SinPago` | `cobro_neto = 0` |
| `Parcial` | `0 < cobro_neto < total` |
| `Pagado` | `cobro_neto = total` |
| `Excedente` | `cobro_neto > total` (solo si se aprueba sobrepago; ver D-04) |

- Tras una **devolución**, el estado se recalcula con el nuevo `cobro_neto` en la misma transacción (p. ej. `Pagado → Parcial`; §18.3). La **anulación** tampoco tiene efecto directo propio: al excluir el pago anulado de `pagos_activos` el estado se recalcula en esa misma transacción.
- El estado del pago se recalcula en la misma transacción que registra cada pago, anulación o devolución (§5.7, §18.9).
- **Evaluación ordenada (revisión 1.3, §19.3):** las condiciones de la tabla se evalúan en orden `Excedente` → `Pagado` → `Parcial` → `SinPago`; gana la primera que se cumpla. Esto desambigua los pedidos con `total = 0`, donde `cobro_neto = 0` y `cobro_neto = total` son simultáneamente ciertos (estado resultante: `Pagado` — ver §19.3 y D-18).
- El método de pago **no** es un estado del pedido: cada pago lleva su **propio** `payment_method`; un mismo pedido puede tener pagos con métodos distintos.

### 5.4 Cancelaciones, anulaciones y devoluciones (términos diferenciados)

Se distinguen tres operaciones con efectos distintos y auditables:

| Operación | Objeto | Efecto | Requiere dinero en el sistema |
|---|---|---|---|
| **Cancelación de pedido** | `Order` | Cambia `order_status` a `Cancelado`; excluye el importe de las **ventas** del período; **no toca** los pagos existentes | No |
| **Anulación de pago** | `Payment` (`void`) | Marca un registro de pago **incorrecto** como anulado (`is_voided=true`); el monto deja de contar en cobros y en el estado del pago; se conserva la fila y quién/por qué (auditoría). **Rechazada si el pago ya tiene devoluciones** (§18.5) | No (se registra que el pago no era válido) |
| **Devolución** | `Refund` (nueva entidad) | Devuelve **dinero efectivamente recibido** al cliente; genera un registro propio vinculado al pago original | **Sí** — refleja salida de dinero |

Reglas:

1. **El dinero efectivamente recibido no desaparece de los informes** porque el pedido se haya cancelado: los cobros brutos siguen contabilizando el pago por su `paid_at`; si el dinero se devuelve, se registra una **devolución** que aparece en su propia columna.
2. **Las devoluciones se reflejan en los ingresos netos:** `ingreso_neto = cobros_brutos − devoluciones` del período.
3. Toda anulación y toda devolución son **auditable**s: quién, cuándo, por qué (motivo/observación), vinculadas a su pago original. Nunca se borran filas de pagos.
4. **Cancelación con pagos:** cancelar no exige ni provoca automáticamente la anulación de pagos. Si se devolvió dinero, se registra una devolución de forma explícita y auditable (ver D-03 y D-16).
5. Un pago **anulado** no puede recibir devoluciones (solo un pago activo con dinero recibido); **inversamente, un pago con devoluciones no puede anularse** (`refunded_total > 0` → anulación rechazada con `409`; §18.5).
6. **Devoluciones en pedidos no cancelados:** permitidas cuando exista un **motivo válido** (`reason NOT NULL`) y con rol `Admin` (D-17); **no exigen cancelar el pedido** (revisión 1.2, §18.6 — propuesta sujeta a confirmación en D-16).
7. **Sin pagos nuevos en pedidos cancelados:** registrar un pago sobre un pedido `Cancelado` se rechaza (`409`/`422`); sobre un pedido cancelado solo proceden **devoluciones** (devolver dinero) y anulaciones correctivas (§18.7).
8. El dinero recibido en un pedido cancelado que aún no se ha devuelto se expone como indicador auxiliar **`por_devolver`**, nunca como saldo pendiente de cobro (§18.7).

### 5.5 Pagos parciales, completos y saldos

- Se pueden registrar **N pagos** por pedido (parciales), cada uno con: monto, **método de pago propio**, fecha/hora, referencia/observación.
- Un mismo pedido admite **pagos con métodos de pago diferentes** (efectivo + transferencia, etc.).
- **Fórmula unificada del saldo (revisión 1.2, §18.2):** `saldo_pendiente = max(0, total − pagos_activos + devoluciones)`, es decir `max(0, total − cobro_neto)`. Las devoluciones **incrementan** el saldo por cobrar (el dinero volvió al cliente).
- Un nuevo pago se valida contra este mismo saldo (devoluciones incluidas): el dinero devuelto puede volver a cobrarse.
- Un pedido se considera **pagado** cuando `cobro_neto` iguala el total (§5.3).
- Las **devoluciones** no reducen el total del pedido: afectan a los ingresos netos (restan) y **incrementan** el saldo por cobrar (§18.2).
- Pagos, anulaciones y devoluciones se registran dentro de **transacciones** que actualizan derivados (`payment_status`, saldos) de forma consistente (§5.7, §18.9).

### 5.6 Indicadores de ventas e ingresos (criterios temporales)

| Indicador | Definición | Criterio temporal (campo) | Incluye anulados | Incluye devoluciones |
|---|---|---|---|---|
| **Ventas registradas** | `Σ total` de pedidos **no cancelados** | `registered_at` (o `scheduled_delivery_at`/`delivered_at` con filtro `basis` — D-06) | Pedidos **cancelados** excluidos de ventas | No aplica (las devoluciones no tocan ventas) |
| **Cobros brutos recibidos** | `Σ amount` de **pagos activos** (no anulados) | `paid_at` del pago | No (anulados excluidos) | No — un cobro no se borra por devolverse |
| **Devoluciones** | `Σ amount` de devoluciones registradas | `refunded_at` de la devolución | No aplica | Es la columna misma |
| **Ingresos netos recibidos** | `cobros_brutos − devoluciones` | Combinación de `paid_at` y `refunded_at` en el período | No | Sí — restan |
| **Saldos pendientes de cobro** | `Σ_{pedidos no cancelados} max(0, total − pagos_activos + devoluciones)` — suma de saldos **por pedido**; **excluye por completo los pedidos cancelados** (§18.2, §18.7) | Instantáneo al cierre del período (snapshot) + filtros de fecha sobre pedidos | No | Sí — incrementan lo pendiente |

Reglas anti-duplicación/exclusión:

- Cada evento (venta, cobro, devolución) se contabiliza **una sola vez** por su propio campo temporal; nunca se mezclan criterios de fecha en un mismo indicador.
- Un cobro de un pedido registrado en un período anterior **sí cuenta** en cobros del período actual (criterio `paid_at`); la venta ya contó en su período. Los informes exponen las series por separado para no duplicar importes.
- Los pagos **anulados** no cuentan en ningún indicador de cobro (solo en auditoría). Las **devoluciones** nunca se descuentan de "cobros brutos": solo de "ingresos netos".
- Los **pedidos cancelados** no generan saldo pendiente de cobro (§18.7): el dinero recibido que aún **no se ha devuelto** se expone como indicador auxiliar `por_devolver = Σ cobro_neto` sobre pedidos cancelados (no integra los cinco indicadores principales).

### 5.7 Consistencia transaccional

- **Agregado Order** (pedido + líneas): registrar/editar pedido = cabecera + líneas + recalcular total + snapshots en **una sola transacción** (Unit of Work).
- **Agregado Payment** (pagos + devoluciones): registrar pago / anular / devolver = filas afectadas + recalcular derivados del pedido (`payment_status`, saldo) en **una sola transacción**.
- **Entre agregados** (pedido ↔ pagos): al operar sobre pagos se lee y valida el pedido en curso (mismo `DbContext`, misma conexión, misma transacción del Unit of Work); no hay transacciones distribuidas porque todo vive en el mismo esquema PostgreSQL. **Toda operación financiera (pago, anulación, devolución) incrementa `orders.row_version` en esa misma transacción** — aunque `payment_status` no cambie de valor — para serializar la validación de saldo ante operaciones concurrentes; si otra transacción modificó el pedido primero, la **concurrencia optimista** (`row_version`) falla la operación con `409` (§18.9).
- Cambiar estado del pedido = validar transición + persistir en una transacción.
- **Concurrencia optimista (`row_version`):** presente en `orders` y en `payments` (agregados `Order` y `Payment`). **`refunds` no lleva `row_version`**: las devoluciones son filas **append-only** (nunca se actualizan ni se borran); la serialización de la invariante de devolución se logra actualizando `payments` (`refunded_total` + `row_version`) en la misma transacción (§18.4, §18.8). La estrategia exacta de EF Core/PostgreSQL está definida en §18.8.
- Los informes de lectura usan proyecciones/consultas consistentes (mismo contexto de base de datos; sin lecturas eventualmente inconsistentes entre tablas).

---

## 6. Modelo de dominio

### 6.1 Entidades y conceptos

| Entidad / VO | Tipo | Descripción |
|---|---|---|
| `Client` | Entidad | Cliente: nombre, teléfono, dirección por defecto, observaciones, activo |
| `Product` | Entidad | Producto: nombre, descripción, precio vigente, activo |
| `Order` | **Aggregate Root** | Pedido: snapshots (cliente, dirección), fechas, totales, estados, **solo sus líneas** como hijos |
| `OrderLine` | Entidad (hijo del aggregate Order) | Línea: snapshot de producto, cantidad, precio unitario histórico, subimporte |
| `Payment` | **Aggregate Root independiente** | Pago: monto, **método de pago propio**, fecha, referencia, estado (activo/anulado), **`refunded_total`** (suma de sus devoluciones, siempre ≤ monto); referencia a `OrderId` (no es hijo del aggregate Order — ver §6.3) |
| `Refund` | Entidad (hijo del aggregate Payment) | Devolución: monto, fecha, motivo, vinculada a un pago activo; auditable |
| `User` | Entidad | Usuario del sistema (autenticación, rol) |
| `Money` | Value Object | Importe en **NIO** (`C$`), 2 decimales (moneda única, sin campo `currency` por registro) |
| `OrderNumber` | Value Object | Número/identificador legible del pedido (ej. correlativo) — ver D-07 |

### 6.2 Relaciones

```mermaid
erDiagram
    CLIENT ||--o{ ORDER : tiene
    PRODUCT ||--o{ ORDER_LINE : referencia
    ORDER ||--|{ ORDER_LINE : contiene
    ORDER ||--o{ PAYMENT : "referencia OrderId"
    PAYMENT ||--o{ REFUND : contiene
    USER ||--o{ ORDER : registra
    USER ||--o{ PAYMENT : registra
    USER ||--o{ REFUND : registra

    CLIENT {
        uuid id PK
        string name
        string phone
        string address
        bool is_active
    }
    PRODUCT {
        uuid id PK
        string name
        decimal unit_price
        bool is_active
    }
    ORDER {
        uuid id PK
        string order_number UK
        uuid client_id FK
        string client_name_snapshot
        string client_phone_snapshot
        string delivery_address_snapshot
        timestamptz registered_at
        timestamptz scheduled_delivery_at
        enum order_status
        enum payment_status
        decimal total
        uuid created_by FK
        int row_version
    }
    ORDER_LINE {
        uuid id PK
        uuid order_id FK
        uuid product_id FK "nullable"
        string product_name "snapshot"
        decimal unit_price "snapshot"
        int quantity
        decimal subtotal
    }
    PAYMENT {
        uuid id PK
        uuid order_id FK
        decimal amount
        enum payment_method "propio del pago"
        timestamptz paid_at
        bool is_voided
        string reference
        string void_reason "si is_voided"
        decimal refunded_total "suma de devoluciones, <= amount"
        uuid created_by FK
        int row_version
    }
    REFUND {
        uuid id PK
        uuid payment_id FK
        decimal amount
        timestamptz refunded_at
        string reason
        uuid created_by FK
    }
    USER {
        uuid id PK
        string username UK
        string password_hash
        enum role
        bool is_active
    }
```

> **Nota:** `payment_method` fue **eliminado de `orders`** (revisión 1.1). El método pertenece a cada `payment`; un mismo pedido puede tener pagos con métodos distintos.
>
> **Nota (revisión 1.2):** `payments.refunded_total` es el acumulado de devoluciones del pago (invariante `≤ amount`, §18.4). `row_version` existe solo en `orders` y `payments`; `refunds` es append-only y no lo necesita (§18.8).

### 6.3 Decisiones de dominio pragmático (DDD)

- **Aggregate Order**: cabecera + líneas (y snapshots de cliente/producto) se persisten y transaccionan juntos. No contiene pagos como hijos. No hay aggregate de "inventario".
- **Aggregate Payment independiente (revisión 1.1):** `Payment` (con `Refund` como hijo) es un **aggregate root propio**, relacionado con el pedido mediante `OrderId`. Justificación:
  - **Responsabilidades distintas:** el ciclo de vida de un pago (registrar, anular, devolver) no depende de las líneas del pedido; solo necesita `total`/saldo del pedido como contexto de validación.
  - **Ciclo de vida propio:** los pagos se crean/editan/anulan/devuelven mucho después de que el pedido esté cerrado; mantenerlos dentro de `Order` forzaría a cargar y re-guardar el aggregate completo del pedido en cada operación de pago.
  - **Tamaño y concurrencia:** `Order` no crece con cada pago/devolución; la concurrencia optimista se aplica por separado (`row_version` en cada aggregate).
  - La coherencia entre ambos aggregates **no** se busca con invariantes cruzados dentro de un mismo objeto, sino en la capa Application (handlers) + la transacción del Unit of Work (§5.7).
- **Garantía de consistencia transaccional entre agregados:** ambos aggregates comparten el mismo `DbContext` y la misma conexión; el Unit of Work abre una transacción, aplica los cambios de **ambos** aggregates y confirma (rollback si algo falla). La validación de "pago no excede el saldo" se hace en el handler leyendo el pedido dentro de esa misma transacción; la concurrencia optimista (`row_version`) detecta ediciones simultáneas. No se usan sagas ni mensajes: el dominio es monolítico y transaccional (pragmatismo DDD).
- **Sin eventos de dominio complejos** en fases iniciales; se usan efectos secundarios explícitos en handlers (pragmatismo).
- **Sin bounded contexts formales**: el dominio es único y coherente; la organización por carpetas refleja módulos de negocio (Screaming Architecture), no subdominios estratégicos.
- Tipos `enum` en C# + `text` con `CHECK` o `postgres` enum en PG (decisión D-08: preferencia por `text + CHECK` para evolución simple).

---

## 7. Modelo de datos (PostgreSQL)

### 7.1 Tablas

| Tabla | Propósito | Índices principales | Restricciones |
|---|---|---|---|
| `users` | Usuarios/auth | `UX_users_username` | `role IN (...)`, `password_hash NOT NULL` |
| `clients` | Clientes | `IX_clients_phone`, `IX_clients_name` (búsqueda), parcial `WHERE is_active` | `phone NOT NULL`, `name NOT NULL` |
| `products` | Catálogo | `IX_products_name`, parcial `WHERE is_active` | `unit_price >= 0`, `unit_price numeric(12,2)` |
| `orders` | Pedidos (**sin `payment_method`** — revisión 1.1) | `IX_orders_client_id`, `IX_orders_registered_at DESC`, `IX_orders_scheduled_delivery_at`, `IX_orders_status`, `IX_orders_payment_status`, `UX_orders_order_number` | FK cliente, snapshots `NOT NULL`, `total >= 0`, `CHECK` de estados, `row_version` (token de concurrencia, §18.8) |
| `order_items` | Líneas | `IX_order_items_order_id` | FK order, `quantity > 0`, `unit_price >= 0`, `subtotal >= 0` |
| `payments` | Pagos (**aggregate independiente**; método propio por pago) | `IX_payments_order_id`, `IX_payments_paid_at` (parcial `WHERE NOT is_voided`), `IX_payments_payment_method` | FK order, `amount > 0`, `payment_method NOT NULL`, `is_voided`, `void_reason` si anulado, `refunded_total >= 0`, **`CHECK refunded_total <= amount`**, **`CHECK refunded_total = 0 OR NOT is_voided`** (anulado ⇒ sin devoluciones, §18.4/§18.5), `row_version` (token de concurrencia, §18.8) |
| `refunds` | Devoluciones de dinero recibido (auditable; **append-only, sin `row_version`**) | `IX_refunds_payment_id`, `IX_refunds_refunded_at` | FK payment, `amount > 0`, `reason NOT NULL`, CHECK `amount <= payment.amount` (guarda **por fila** — insuficiente sola; el límite **acumulado** lo garantiza `payments.refunded_total` + CHECK, §18.4) |
| `order_status_history` (opcional, D-09) | Auditoría de cambios de estado | `IX_..._order_id`, `IX_..._changed_at` | FK order |

> **Eliminado:** columna `payment_method` en `orders` (revisión 1.1, observación 1). **Agregada:** tabla `refunds` (revisión 1.1, observación 2). **Agregados (revisión 1.2):** `payments.refunded_total` + `CHECK`s de invariantes y semántica de `row_version` (§18.4, §18.8).

### 7.2 Tipos y convenciones

- **PK:** `uuid` generado en aplicación (`uuid-ossp`/`gen_random_uuid()` como respaldo).
- **Temporal:** `timestamptz` (UTC) en todas las fechas. Zona horaria del negocio: **`America/Managua`**. Persistencia en **UTC**; conversión a hora local para presentación y para interpretar filtros de fecha (revisión 1.1, observación 7).
- **Rangos de fecha:** intervalos **semiabiertos `[inicio, fin)`** — `inicio` inclusive, `fin` exclusive — para evitar problemas de precisión en los límites (p. ej. un evento en `23:59:59.999` no se pierde ni se duplica entre días).
- **Moneda:** única **NIO** (`C$`), `numeric(12,2)`; sin columna de moneda.
- **Enums:** `text` + `CHECK` (recomendado) o tipos enum de PostgreSQL (D-08).
- **Auditoría:** columnas `created_at`, `updated_at`, `created_by` donde aplique; anulaciones y devoluciones conservan motivo y autor.
- **Concurrencia:** `row_version integer NOT NULL DEFAULT 0` en `orders` y `payments` como token de concurrencia optimista (semántica, mantenimiento y estrategia EF en §18.8). `refunds` no lleva `row_version` (append-only).
- **Soft delete:** `is_active` en `clients` y `products` (no se borran filas con historial); los pedidos, pagos y devoluciones **nunca** se borran.

### 7.3 Diagrama ER

```mermaid
erDiagram
    users ||--o{ orders : "crea"
    users ||--o{ payments : "registra"
    users ||--o{ refunds : "registra"
    clients ||--o{ orders : ""
    orders ||--|{ order_items : ""
    orders ||--o{ payments : "OrderId"
    payments ||--o{ refunds : ""
    products ||--o{ order_items : "referencia (nullable)"
```

---

## 8. Arquitectura propuesta

### 8.1 Patrones obligatorios y su aplicación

| Patrón | Aplicación en Nina |
|---|---|
| **Clean Architecture** | 4 proyectos: `Domain` (centro), `Application` (casos de uso), `Infrastructure` (EF Core, JWT, Serilog), `Api` (HTTP). Dependencias solo hacia adentro. |
| **Screaming Architecture** | Carpetas organizadas por **módulo de negocio** (`Features/Orders`, `Features/Clients`...), no por tipo técnico (`Controllers/`, `Services/`, `Repositories/`). |
| **CQRS** | Commands (escritura, validados, transaccionales) separados de Queries (lectura, proyecciones directas, sin pasar por entidades de dominio cuando no es necesario). |
| **Repository Pattern** | Repositorios por agregado (`IOrderRepository`, `IClientRepository`, `IPaymentRepository`...) en `Application`, implementados en `Infrastructure`. Sin "generic repository" genérico innecesario. |
| **Unit of Work** | `IUnitOfWork.SaveAsync()` que aplica todos los cambios de la operación (pueden abarcar **dos agregados**: Order y Payment) en una transacción. |
| **Strategy Pattern** | Solo con **comportamientos intercambiables reales** (revisión 1.1, observación 5): agregación temporal de informes (`Day`/`Week`/`Month`) y, si en el futuro apareciera lógica distinta por método de pago (p. ej. comisiones o reglas de conciliación), detrás de un puerto en Application. **No** se crean estrategias para métodos de pago que solo son valores/categorías (son un `enum`, no una estrategia). Detalle y justificación en §10.2. |
| **DDD pragmático** | Agregados `Order` (raíz con sus líneas) e `Payment` independiente (con sus devoluciones), relacionados por `OrderId`; invariantes por aggregate; value objects ligeros; sin sobre-ingeniería (sin event sourcing, sin CQRS de infraestructura separada). |

### 8.2 Diagrama de capas y dependencias

```mermaid
graph TB
    subgraph "Api (Presentation)"
        EP[Endpoints Minimal API / Controllers]
        MW[Middleware: auth, errores, logging]
    end
    subgraph "Application"
        CMD[Commands + Handlers + Validators]
        QRY[Queries + Handlers]
        PORTS[Interfaces: IOrderRepository, IPaymentRepository, IUnitOfWork, IDateTime, ICurrentUser]
    end
    subgraph "Domain"
        AGG[Aggregate Roots: Order, Payment]
        ENT[Entities: OrderLine, Refund, Client, Product, User]
        VO[Value Objects, Enums, Rules]
        DS[Domain Services: OrderCalculator, PaymentStatusResolver]
    end
    subgraph "Infrastructure"
        EF[EF Core DbContext + Configurations]
        REPO[Repository Implementations]
        UOW[UnitOfWork EF]
        JWT[JWT Token Service]
        LOG[Serilog Setup]
    end
    EP --> CMD
    EP --> QRY
    CMD --> PORTS
    QRY --> PORTS
    CMD --> AGG
    QRY --> AGG
    AGG --> VO
    REPO -.->|implements| PORTS
    UOW -.->|implements| PORTS
    EF --> REPO
    EP --> JWT
    EP --> LOG
```

**Regla de dependencia:** `Api → Application → Domain` y `Infrastructure → Application + Domain`. `Domain` no depende de nadie.

### 8.3 Flujo CQRS de una operación

```mermaid
sequenceDiagram
    participant C as Cliente HTTP
    participant A as Api (endpoint)
    participant H as Handler (Application)
    participant V as Validator (FluentValidation)
    participant D as Domain
    participant R as Repository/UoW (Infrastructure)
    participant DB as PostgreSQL

    C->>A: POST /orders
    A->>H: Send(CreateOrderCommand)
    H->>V: ValidateAsync
    alt inválido
        V-->>C: 400 ValidationProblemDetails
    else válido
        H->>D: Order.Create(...) calcula total, aplica invariantes
        H->>R: Add(order) + SaveAsync (UoW)
        R->>DB: BEGIN...COMMIT
        DB-->>C: 201 + OrderDto
    end
```

---

## 9. Estructura de proyectos y directorios

### 9.1 Solución propuesta

```
nina-orders-api/
├── docs/
│   └── fase-1-auditoria-arquitectura.md      ← este informe
├── src/
│   ├── Nina.Api/                              # Composition root: endpoints, middleware, DI, Swagger/OpenAPI, CORS, JWT
│   ├── Nina.Application/                      # Casos de uso (CQRS), validadores, DTOs, interfaces (puertos)
│   │   ├── Features/
│   │   │   ├── Auth/
│   │   │   ├── Clients/
│   │   │   ├── Products/
│   │   │   ├── Orders/
│   │   │   ├── Payments/
│   │   │   ├── Sales/                         # ventas e ingresos
│   │   │   ├── Dashboard/
│   │   │   └── Reports/
│   │   ├── Common/                            # Result, errors, pagination, behaviors
│   │   └── DependencyInjection.cs
│   ├── Nina.Domain/                           # Agregados, VOs, enums, reglas de negocio, exceptions de dominio
│   │   ├── Orders/
│   │   ├── Clients/
│   │   ├── Products/
│   │   ├── Payments/
│   │   └── Common/
│   └── Nina.Infrastructure/                   # EF Core, repositories, UoW, JWT, Serilog, migrations
│       ├── Persistence/
│       │   ├── Configurations/
│       │   ├── Migrations/
│       │   └── Repositories/
│       ├── Authentication/
│       └── DependencyInjection.cs
├── tests/
│   ├── Nina.Domain.Tests/                     # Reglas de negocio puras (xUnit)
│   ├── Nina.Application.Tests/                # Handlers con mocks
│   └── Nina.IntegrationTests/                 # API + PostgreSQL (Testcontainers o PG local)
├── scripts/                                   # utilidades (seed, reset DB)
├── docker-compose.yml                         # postgres + api (fase posterior)
├── Dockerfile
├── Directory.Build.props                      # TFM net10.0, nullable, implicit usings, analyzers
├── Directory.Packages.props                   # Central Package Management (CPM)
├── global.json                                # fija SDK 10.x
├── .editorconfig
├── .gitignore
├── .env.example                               # variables de entorno documentadas (sin secretos)
├── nina-orders-api.sln
└── README.md
```

> **Organización Screaming:** dentro de `Application` y `Domain`, la primera nivel de carpetas es el **módulo de negocio** (`Orders`, `Clients`...), no `Controllers/Services/Repositories`. Los archivos técnicos (`*Repository.cs`, `*Validator.cs`) viven dentro de su módulo.

### 9.2 Justificación de proyectos

| Proyecto | Contenido | Referencias |
|---|---|---|
| `Nina.Domain` | Agregados, enums, value objects, cálculos puros | **ninguna** (solo BCL) |
| `Nina.Application` | Commands/Queries/Handlers/DTOs/validators/interfaces | `Domain` |
| `Nina.Infrastructure` | EF Core, repos, UoW, JWT, Serilog sinks | `Application`, `Domain` |
| `Nina.Api` | Endpoints, middleware, DI composition, OpenAPI | `Application`, `Infrastructure` |
| Tests | xUnit (+ Testcontainers para integración) | según capa |

---

## 10. Aplicación de patrones de diseño

### 10.1 CQRS — clasificación de operaciones

| Módulo | Commands (escritura) | Queries (lectura) |
|---|---|---|
| Auth | `Login`, `RefreshToken` | `GetCurrentUser` |
| Clients | `CreateClient`, `UpdateClient`, `DeactivateClient` | `GetClientById`, `SearchClients`, `ListClients` |
| Products | `CreateProduct`, `UpdateProduct`, `DeactivateProduct` | `GetProductById`, `ListProducts` |
| Orders | `CreateOrder`, `UpdateOrder` (solo estados editables), `ChangeOrderStatus`, `CancelOrder` | `GetOrderById`, `ListOrders` (filtros) |
| Payments | `RegisterPayment`, `VoidPayment` (anulación), `RegisterRefund` (devolución) | `ListOrderPayments`, `GetPaymentById`, `ListPaymentRefunds` |
| Sales | — | `GetSalesSummary` (ventas, cobros brutos, devoluciones, netos), `GetIncomeSeries` |
| Dashboard | — | `GetDashboardSummary` |
| Reports | — | `GetOrdersReport`, `GetSalesReport`, `GetPaymentsReport`, `GetRefundsReport` |

### 10.2 Strategy Pattern — criterio de aplicación y casos concretos

**Criterio (revisión 1.1, observación 5):** Strategy se aplica **solo** cuando existe un **comportamiento intercambiable real** (misma entrada, algoritmo/política distinta seleccionable en runtime o por configuración). **No** se crea una estrategia por cada valor/categoría de un enumerado: los métodos de pago (`Efectivo`, `Transferencia`, `Tarjeta`, ...) son **valores de un `enum`** con datos; no justifican una familia de clases Strategy mientras no haya lógica diferenciada.

Casos aplicados (y solo estos):

| # | Estrategia | Comportamiento intercambiable | Justificación |
|---|---|---|---|
| 1 | `IReportPeriodAggregationStrategy` (`Day` / `Week` / `Month`) | Cómo se agrupan las series temporales de ventas/cobros/devoluciones en informes | El algoritmo de bucketing temporal varía por selección (query param `granularity`); agregar un `Quarter` no modifica los handlers |
| 2 | `IPasswordHasher` (puerto sobre el hasher de ASP.NET Core) | Algoritmo de hash de contraseñas | Ya es una estrategia del framework; se traslada detrás de un puerto de `Application` para poder testearlo con un doble |

**Casos que NO son Strategy (explícitamente descartados):**

- ❌ **Métodos de pago como estrategias:** son valores de `enum` (`payment_method`) con validaciones simples en el mismo validador. Si en el futuro apareciera lógica real y variable (p. ej. comisiones por transferencia, conciliación bancaria), **entonces** se introduciría `IPaymentMethodBehavior` detrás de un puerto — no antes (YAGNI).
- ❌ **Serialización/presentación de moneda:** moneda única NIO (`C$`); no hay comportamiento intercambiable.
- ❌ **Cálculo de totales:** una sola fórmula fija en el dominio, no una familia de estrategias.

> `IPasswordHasher` figura en la tabla como implementación enmascarada de una decisión ya tomada, no como creación de nueva abstracción innecesaria.

### 10.3 Pipeline transversal (behaviors)

En `Application` (con el mediador que se elija):

1. `ValidationBehavior` — ejecuta FluentValidation, falla con `400` antes del handler.
2. `LoggingBehavior` — estructura el request/response (sin PII).
3. `UnitOfWorkBehavior` (solo commands) — abre transacción y confirma al final del handler.

---

## 11. Seguridad

### 11.1 Autenticación y autorización

> **Alcance (revisión 1.1, observación 8):** se trata de un **emprendimiento pequeño**. Se evita complejidad innecesaria: sin proveedores externos OAuth/OIDC, sin gestión de tenants, sin flujo de reset de contraseñas por email en las primeras fases (se crea admin/usuarios por seed/consola).

- **JWT Bearer** de corta duración (access token 15–60 min) + **refresh token** rotativo (opcional pero recomendado; D-11).
- **Roles mínimos viables:**
  - `Admin` — todo (incluye usuarios, anulaciones y devoluciones).
  - `Operator` — operación diaria: clientes, productos (consulta), pedidos, registro de pagos.
  - *No se implementa `Viewer` ni jerarquías de rol hasta que exista una necesidad real.*
- Todos los endpoints de negocio exigen autenticación; los de solo lectura se limitan por rol simple (`Admin` / `Operator`).
- Endpoints públicos únicamente: `POST /api/auth/login`, `GET /health`, y OpenAPI en desarrollo (D-12).

### 11.2 Contraseñas

- **Recomendación firme (revisión 1.1):** usar el mecanismo seguro de hash de **ASP.NET Core**: `PasswordHasher<TUser>` de `Microsoft.AspNetCore.Identity` (implementa **PBKDF2** con salt aleatorio y re-hash ante mejoras de parámetros). Es el mecanismo soportado y mantenido por el framework; **no** se implementa hash propio ni se usan MD5/SHA simple.
- `IPasswordHasher` se consume detrás de un puerto en `Application` (Strategy enmascarada, §10.2) para testear con dobles.
- Políticas: mínimo 8–12 caracteres, complejidad básica, sin almacenar en claro, nunca loguear.
- Seed inicial de admin desde variable de entorno (no hardcodear credenciales en repo).

### 11.3 JWT

- Secretos de firma en **variables de entorno / user-secrets / secret store**, jamás en el repo.
- Validar `issuer`, `audience`, `exp`, `signature`; `ClockSkew` mínimo.
- No incluir PII sensible innecesaria en el payload (evitar teléfono/dirección en claims).

### 11.4 Validación de datos

- **FluentValidation** en la capa `Application` para todo command/query de entrada (tamaños, formatos, rangos de fecha, cantidades > 0, montos ≥ 0).
- Validación de modelo también en el borde (DTOs con atributos mínimos + ProblemDetails `400`).
- Sanitización de strings (trim, límites de longitud) antes de persistir.

### 11.5 Protección de endpoints

- `[Authorize]` global por defecto; `AllowAnonymous` explícito solo donde corresponda.
- Rate limiting (`AddRateLimiting`) en login y endpoints sensibles.
- CORS: whitelist de orígenes del frontend por variable de entorno; credenciales solo si aplica; nunca `*` en producción.
- HTTPS redirect + HSTS en producción.

### 11.6 Manejo de excepciones

- Middleware global de excepciones → `ProblemDetails` (RFC 7807): `400` validación, `401/403` auth, `404` no encontrado, `409` conflicto de estado, `422` regla de negocio, `500` genérico sin stack trace al cliente.
- Excepciones de dominio (`OrderInvalidTransitionException`...) mapeadas a códigos de error estables.

### 11.7 Logging

- **Serilog** con estructura (JSON en producción, consola en dev): `RequestLoggingMiddleware` con duración, status, correlación (`CorrelationId`).
- **Nunca** loguear: contraseñas, tokens, connection strings completos, payloads completos con PII (teléfono/dirección se registran de forma enmascarada o solo IDs).

### 11.8 Variables de entorno y secretos

| Variable | Ejemplo | Uso |
|---|---|---|
| `ConnectionStrings__Default` | `Host=localhost;...` | PostgreSQL |
| `Jwt__Issuer` / `Jwt__Audience` | `nina-api` | JWT |
| `Jwt__SecretKey` | *(solo en secret store)* | Firma JWT |
| `Seed__AdminPassword` | *(solo en secret store)* | Seed inicial |
| `Cors__AllowedOrigins` | `https://app.example.com` | CORS |

- `.env.example` documentado; `.env` y `appsettings.*.Production.json` con secretos **ignorados por git** (`.gitignore` desde la FASE 2).
- En producción: secret manager / variables de entorno del contenedor o del orquestador; rotación del secreto JWT.

### 11.9 Protección de información personal (PII)

- Clientes contienen nombre, teléfono y dirección → **PII**.
- Minimización: solo se persiste lo necesario; respuestas de listados permiten proyección (no devolver todo si no se necesita).
- Derechos de retención/borrado: soft-delete de clientes (los pedidos históricos mantienen el snapshot mínimo exigido por el negocio — D-13).
- Logs y trazas sin PII en claro (ver §11.7).

---

## 12. Diseño de API

### 12.1 Convenciones

- Prefijo **`/api/v1`** (versionado desde el inicio).
- Respuestas JSON con `camelCase`; fechas ISO-8601 UTC.
- Errores en formato **ProblemDetails**.
- Paginación: query params `page` (1-based), `pageSize` (default 20, máx 100), respuesta con `{ items, page, pageSize, totalCount, totalPages }`.
- Ordenamiento: `sort=field:asc|desc` (whitelist de campos por recurso).
- Filtros de fecha en informes: `from` / `to` interpretados en **`America/Managua`** y convertidos a UTC en el servidor; el intervalo es **semiabierto `[from, to)`** — `from` inclusive, `to` exclusive (revisión 1.1). Ej.: para todo el día 2026-11-30 se envía `from=2026-11-30&to=2026-12-01` (o con offsets ISO-8601 equivalentes).
- Moneda en respuestas: siempre NIO (`C$`), 2 decimales.

### 12.2 Endpoints — Commands

| Método | Ruta | Command | Rol | Módulo |
|---|---|---|---|---|
| POST | `/api/v1/auth/login` | `LoginCommand` | Anónimo | Auth |
| POST | `/api/v1/auth/refresh` | `RefreshTokenCommand` | Anónimo/token | Auth |
| POST | `/api/v1/clients` | `CreateClientCommand` | Operator+ | Clients |
| PUT | `/api/v1/clients/{id}` | `UpdateClientCommand` | Operator+ | Clients |
| DELETE | `/api/v1/clients/{id}` | `DeactivateClientCommand` | Admin | Clients |
| POST | `/api/v1/products` | `CreateProductCommand` | Admin | Products |
| PUT | `/api/v1/products/{id}` | `UpdateProductCommand` | Admin | Products |
| DELETE | `/api/v1/products/{id}` | `DeactivateProductCommand` | Admin | Products |
| POST | `/api/v1/orders` | `CreateOrderCommand` | Operator+ | Orders |
| PUT | `/api/v1/orders/{id}` | `UpdateOrderCommand` | Operator+ | Orders |
| PATCH | `/api/v1/orders/{id}/status` | `ChangeOrderStatusCommand` | Operator+ | Orders |
| POST | `/api/v1/orders/{id}/cancel` | `CancelOrderCommand` | Operator+ | Orders |
| POST | `/api/v1/orders/{id}/payments` | `RegisterPaymentCommand` (incluye `paymentMethod` propio) | Operator+ | Payments |
| POST | `/api/v1/payments/{id}/void` | `VoidPaymentCommand` (anulación de pago incorrecto, con motivo) | Admin | Payments |
| POST | `/api/v1/payments/{id}/refunds` | `RegisterRefundCommand` (devolución de dinero recibido, con motivo) | Admin | Payments |

### 12.3 Endpoints — Queries

| Método | Ruta | Query | Rol | Módulo |
|---|---|---|---|---|
| GET | `/api/v1/auth/me` | `GetCurrentUserQuery` | Autenticado | Auth |
| GET | `/api/v1/clients` | `ListClientsQuery` (q, page, sort) | Operator+ | Clients |
| GET | `/api/v1/clients/{id}` | `GetClientByIdQuery` | Operator+ | Clients |
| GET | `/api/v1/products` | `ListProductsQuery` (q, activos, page, sort) | Operator+ | Products |
| GET | `/api/v1/products/{id}` | `GetProductByIdQuery` | Operator+ | Products |
| GET | `/api/v1/orders` | `ListOrdersQuery` (estado, pago, cliente, fechas, page, sort) | Operator+ | Orders |
| GET | `/api/v1/orders/{id}` | `GetOrderByIdQuery` (incluye líneas y pagos) | Operator+ | Orders |
| GET | `/api/v1/orders/{id}/payments` | `ListOrderPaymentsQuery` | Operator+ | Payments |
| GET | `/api/v1/payments/{id}/refunds` | `ListPaymentRefundsQuery` | Operator+ | Payments |
| GET | `/api/v1/sales/summary` | `GetSalesSummaryQuery` (from, to) — ventas, cobros brutos, devoluciones, netos, saldos | Admin | Sales |
| GET | `/api/v1/incomes/series` | `GetIncomeSeriesQuery` (from, to, granularity) | Admin | Sales |
| GET | `/api/v1/dashboard/summary` | `GetDashboardSummaryQuery` (date?) | Operator+ | Dashboard |
| GET | `/api/v1/reports/orders` | `GetOrdersReportQuery` (from, to, filtros, page, sort, format) | Admin | Reports |
| GET | `/api/v1/reports/sales` | `GetSalesReportQuery` (from, to, granularity, page, sort) | Admin | Reports |
| GET | `/api/v1/reports/payments` | `GetPaymentsReportQuery` (from, to, page, sort) | Admin | Reports |
| GET | `/api/v1/reports/refunds` | `GetRefundsReportQuery` (from, to, page, sort) | Admin | Reports |

### 12.4 Filtros, paginación y ordenamiento para informes

Parámetros comunes de los endpoints de informes:

```
from=2026-11-01                 # inclusive (America/Managua → convertido a UTC)
to=2026-12-01                   # EXCLUSIVO — intervalo semiabierto [from, to)
granularity=day|week|month      (series)
status=Pendiente|...            (opcional)
paymentStatus=Parcial|Pagado|...
clientId=<uuid>
sort=total:desc
page=1&pageSize=50
```

- Rangos **semiabiertos `[from, to)`**: `from` inclusive, `to` exclusive (revisión 1.1). Evita perder o duplicar eventos en los límites (p. ej. al cambiar de día/semana/mes).
- Los valores se interpretan en `America/Managua` y se convierten a UTC en el servidor antes de consultar.
- `totalCount` siempre disponible para paginación del cliente.
- Orden por columnas del resultado (no por expresiones arbitrarias del cliente) para evitar inyección de orden.

### 12.5 Diagrama de desglose de un pedido (respuesta representativa)

```mermaid
graph TD
    O[Order] --> S[snapshots: cliente + dirección]
    O --> L1[Línea: producto A x2 @ precio histórico]
    O --> L2[Línea: producto B x1 @ precio histórico]
    O --> P1[Pago 1: parcial - método efectivo]
    O --> P2[Pago 2: resto - método transferencia]
    P1 --> R1[Devolución parcial opcional]
    O --> ST[estado pedido + estado pago + saldo]
    L1 & L2 --> T[total calculado en servidor]
```

---

## 13. Dependencias propuestas

### 13.1 Runtime / framework

| Paquete | Versión | Justificación |
|---|---|---|
| .NET SDK **10.0.x** | Instalar en FASE 2 | LTS hasta nov 2028; requisito explícito del proyecto |
| `Microsoft.EntityFrameworkCore` + `Npgsql.EntityFrameworkCore.PostgreSQL` | **10.0.x** | ORM alineado a .NET 10; driver oficial PostgreSQL |
| `Microsoft.EntityFrameworkCore.Design` | 10.0.x | Migrations (dev) |
| `Microsoft.AspNetCore.Authentication.JwtBearer` | 10.0.x | JWT Bearer oficial |
| `FluentValidation` + `FluentValidation.DependencyInjectionExtensions` | **12.2.0** | Validación; soporta .NET 10 |
| `Serilog.AspNetCore` (+ sinks File/Console) | **11.0.0** | Logging estructurado, target net10.0 |
| `Microsoft.AspNetCore.OpenApi` | 10.0.x | Generación OpenAPI 3.1 oficial (sin Swashbuckle en plantillas .NET 9+) |
| UI OpenAPI: `Scalar.AspNetCore` **o** `Swashbuckle.AspNetCore.SwaggerUI` | 3.x / 10.x | **Decisión D-02** |
| Mediador: ver D-01 | — | MediatR 13+ tiene licencia dual; alternativas MIT disponibles |

### 13.2 Por qué NO ciertos paquetes

| Paquete | Razón para excluir |
|---|---|
| `FluentValidation.AspNetCore` | **Deprecado** (repo sin mantenimiento, NuGet marcado legacy). Usar validación manual/behavior con `FluentValidation` core. |
| `AutoMapper` | Desde v15 también licencia dual/comercial. Se usa mapeo manual o mapeo explícito (más predecible para DTOs de API). |
| `MediatR` ≥ 13 sin evaluar | Licencia dual RPL-1.5/comercial (Community gratis solo si < $5M ingresos). Ver D-01. |

### 13.3 Testing

| Paquete | Versión | Justificación |
|---|---|---|
| `xunit.v3` (+ adapter) | **4.0.3** | Framework de pruebas moderno, soporta .NET 10 |
| `FluentAssertions` o `Shouldly` | última | Asserts legibles (verificar licencia actual antes de fijar) |
| `NSubstitute` o `Moq` | última | Mocks en tests de Application |
| `Testcontainers.PostgreSql` | 4.x | PostgreSQL real en tests de integración (requiere daemon Docker) |
| `Microsoft.AspNetCore.Mvc.Testing` | 10.0.x | Tests end-to-end de la API |

### 13.4 DevOps

| Elemento | Versión | Justificación |
|---|---|---|
| `docker-compose.yml` | — | Postgres 16 + api para entorno reproducible |
| `Dockerfile` multi-stage | — | Imagen final minimalista (`mcr.microsoft.com/dotnet/aspnet:10.0`) |
| GitHub Actions (fase posterior) | — | Build + test + lint en PR |

---

## 14. Riesgos

| # | Riesgo | Impacto | Probabilidad | Mitigación |
|---|---|---|---|---|
| R1 | **SDK .NET 10 no instalado** (solo 8.0.404) | Alto: no se puede compilar `net10.0` | Cierta | Instalar SDK 10 + fijar `global.json` en FASE 2 (requiere aprobación para instalar) |
| R2 | **Daemon de Docker apagado** | Medio: no correr tests Testcontainers ni compose | Alta (estado actual) | Iniciar Docker Desktop en FASE 2; fallback: usar PostgreSQL 16 local (ya corriendo) para dev |
| R3 | Licencia de **MediatR ≥ 13** (RPL/comercial) | Medio: costo/legal | Media | Evaluar D-01: MediatR con Community key, o alternativa MIT (`Mediator` de martinothamar, Wolverine, o dispatcher propio) |
| R4 | **FluentValidation.AspNetCore deprecado** | Bajo si se evita | Baja | Usar FluentValidation core con ValidationBehavior/endpoint filter (decisión ya tomada en §13) |
| R5 | Cálculos monetarios con redondeos inconsistentes | Alto: discrepancias contables | Media | `decimal`/`numeric(12,2)` extremo a extremo; redondeo centralizado en dominio; tests de totales |
| R6 | Pérdida de consistencia entre pedido y pagos | Alto | Media | Unit of Work + transacciones; tests de integración de pagos concurrentes |
| R7 | Fuga de PII en logs/errores | Alto: legal/seguridad | Media | Redacción de PII en Serilog; revisión de ProblemDetails; sin secretos en repo (`.gitignore` temprano) |
| R8 | Sin CI/CD ni `.gitignore` al inicio | Medio | Alta (vacío) | Crear `.gitignore` y CI mínimo en FASE 2 antes de código |
| R9 | Cambios de estado concurrentes (doble click, dos usuarios) | Medio | Media | Concurrencia optimista (`row_version`) + manejo de `409` |
| R10 | Conversión UTC ↔ `America/Managua` en bordes de día/semana | Medio | Media | Regla `[from, to)` + pruebas de borde (fines de semana, cambios de horario no aplica a Nicaragua sin DST, inicio de mes) |
| R11 | Alcance de informes mal definido (ventas vs cobros vs netos) | Medio | Media (§5.6 ya define los 5 indicadores) | Validar fórmulas con datos seed en Fase 10; D-06 sigue pendiente para base de fechas de ventas |
| R12 | Repo remoto vacío/sin acceso verificado | Bajo | Media | Confirmar permisos de push en FASE 2 |
| R13 | Devoluciones parciales acumuladas superen el monto del pago | Medio | Media | Invariante por pago `Σ refunds ≤ amount` en 3 capas: validación en agregado `Payment` + columna `payments.refunded_total` con `CHECK` + serialización vía `row_version` (§18.4) |
| R14 | Doble interpretación de "cancelar pedido con pagos" (negocio vs sistema) | Medio | Media | §5.4 fija: cancelar no toca pagos; devolución es operación explícita. Confirmar en D-03/D-16 |

---

## 15. Decisiones pendientes (requieren aprobación)

| ID | Decisión | Opciones | Recomendación |
|---|---|---|---|
| **D-01** | **Mediador / bus de mensajes** para CQRS | (a) MediatR 13+ con licencia Community (gratis si < $5M ingresos, requiere key); (b) `Mediator` (martinothamar) MIT, source-generated, API similar; (c) Wolverine MIT; (d) dispatcher propio (~100 líneas) | **(b) `Mediator` MIT** — misma forma de programar que MediatR sin licencia ni key. Alternativa si se prefiere familiaridad: (a). |
| **D-02** | **UI de OpenAPI** | (a) Scalar; (b) Swagger UI | **(a) Scalar** (moderna, oficialmente documentada por MS para .NET 10); (b) si el equipo prefiere el look clásico Swagger. |
| **D-03** | **Cancelación con pagos registrados** | (a) Prohibir cancelar si hay pagos (exigir anular pagos primero); (b) Permitir cancelar automáticamente devolviendo/ marcando pagos; (c) Cancelar **no toca** los pagos; si hay que devolver dinero, se registra una **devolución explícita** y auditable | **(c)** — coherente con §5.4 (revisión 1.1): conserva el cobro en informes y hace la salida de dinero trazable. *(antes se recomendaba (a); se actualiza por la nueva semántica de devoluciones)* |
| **D-04** | **Sobrepago (pagos > total)** | (a) Bloquear pago que exceda el saldo; (b) Permitir y mostrar excedente; (c) Permitir solo con rol Admin | **(a)** por defecto (regla simple); (c) si hay casos reales de sobrepago. |
| **D-05** | **Moneda** | (a) Moneda única configurable; (b) Multi-moneda; (c) **NIO fija (`C$`)** | ✅ **RESUELTA (revisión 1.1): (c) NIO / `C$`**, moneda única, sin columna `currency` |
| **D-06** | **Definición de "venta" para informes** | (a) Pedidos **no cancelados** por fecha de registro; (b) Solo **entregados** por fecha de entrega; (c) Ambas series disponibles como filtro | **(c)** — exponer filtro `basis=registered\|delivered` con default `registered`; responde a ambas lecturas. |
| **D-07** | **Número de pedido** | (a) UUID puro; (b) Correlativo legible (ej. `ORD-2026-000123`); (c) Ambos (UUID PK + número visible) | **(c)** — UUID como PK, correlativo legible como `order_number` único. |
| **D-08** | **Enums en PostgreSQL** | (a) `text` + `CHECK`; (b) tipos `ENUM` de PostgreSQL | **(a)** — más fácil de evolucionar (agregar valores sin migración de tipo). |
| **D-09** | **Historial de cambios de estado del pedido** | (a) Tabla `order_status_history` desde el inicio; (b) Deferred | **(a)** — barata y valiosa para auditoría desde Fase 8. |
| **D-10** | **Zona horaria** | (a) UTC en BD + tz del negocio en config; (b) hora local sin offset; (c) **`America/Managua`** | ✅ **RESUELTA (revisión 1.1): (c) `America/Managua`**; persistencia UTC, conversión a local para presentación y filtros |
| **D-11** | **Refresh tokens** | (a) Sí, con rotación; (b) Solo access token largo | **(a)** si hay frontend web con sesiones largas; (b) si es API interna de corta duración. |
| **D-12** | **Swagger/Scalar en producción** | (a) Solo en Development; (b) Siempre con auth | **(a)** por defecto. |
| **D-13** | **Borrado de clientes con pedidos** | (a) Solo desactivar (`is_active=false`); (b) Borrado lógico con retención | **(a)** — los pedidos conservan snapshot. |
| **D-14** | **Estrategia de tests de integración** | (a) Testcontainers (requiere Docker daemon); (b) PostgreSQL 16 local; (c) ambos (local en dev, containers en CI) | **(c)**. |
| **D-15** | **Instalación del SDK .NET 10** (restricción de fase) | Se requiere autorización explícita para instalar en la FASE 2 | Aprobar instalación del SDK 10 en FASE 2. |
| **D-16** | **Devoluciones: alcance y reglas** | *(i) Límite:* (a) Devolución total del pago; (b) Parciales acumulables hasta el monto del pago; (c) Parciales sin límite con motivo obligatorio. *(ii) Pedidos no cancelados:* (x) Devolver solo al cancelar el pedido; (y) Permitir devolución con motivo válido **sin cancelar** el pedido | *(i)* ✅ **RESUELTA (revisión 1.2): (b)** — acumulado ≤ monto del pago, enforced en 3 capas (§18.4). *(ii)* **Propuesta (y) aplicada en el documento** (§18.6) — **requiere confirmación del propietario del negocio**: recomendación **(y)** (ajustes reales sin forzar cancelación; motivo `NOT NULL` + rol `Admin` como salvaguardas); (x) es más rígida y obliga a cancelar el pedido por un simple ajuste. |
| **D-17** | **Autorización de anulaciones y devoluciones** | (a) Solo `Admin`; (b) `Admin` y `Operator` | **(a) Solo `Admin`** — son operaciones con efecto financiero. |
| **D-18** | **Pedidos gratuitos (`total = 0`)** (revisión 1.3) | (a) Permitir `total = 0` con estado de pago `Pagado` (evaluación ordenada); (b) Permitir con estado `SinPago`; (c) Prohibir (`total > 0` al crear); (d) Nuevo estado `SinCargo` | **(a)** — la evaluación ordenada de §5.3/§19.3 ya define el estado sin nuevo enum; (b) dejaría pedidos gratuitos eternamente en colas de "impagos"; (c) bloquea usos legítimos (regalos/compensaciones); (d) exige tocar enum, fórmulas e informes. Confirmar antes de la FASE 8. |

---

## 16. Plan de fases posteriores (unificado — 10 fases)

> Cada fase termina con informe técnico y **espera aprobación** antes de continuar (mismo protocolo que la FASE 1).
>
> **Plan unificado (revisión 1.1, observación 9):** exactamente **10 fases** en total, sin contradicciones con la tabla de módulos (§4). Separación explícita de capas: **dominio → persistencia → Application/API → autenticación → funcionalidades → pruebas/Endurecimiento**. Las **pruebas no son una fase aislada**: se ejecutan de forma continua en cada fase (columna "Pruebas" de la tabla) y la Fase 10 cierra con cobertura y endurecimiento.

| Fase | Nombre | Capa / alcance | Pruebas en la fase | Criterios de finalización |
|---|---|---|---|---|
| **FASE 1** | Auditoría y diseño | Auditoría del repo + documento arquitectónico (`docs/fase-1-auditoria-arquitectura.md`) | — (sin código) | Informe en revisión (1.3) — **espera aprobación** |
| **FASE 2** | Andamiaje (skeleton) | Instalar/verificar SDK .NET 10 (D-15), `global.json`, `Directory.Build.props`/`Directory.Packages.props` (CPM), solución + 4 proyectos + proyectos de test, `.gitignore`, `.editorconfig`, `README`, Serilog base, ProblemDetails, OpenAPI, health checks, CORS, plantilla `docker-compose.yml` (Postgres 16), CI mínimo (build+test). **Sin lógica de negocio.** | Verificación manual: build y suite vacía en verde | `dotnet build` limpio, `dotnet test` verde, API responde `/health` y `/openapi/v1.json` |
| **FASE 3** | Dominio | **`Nina.Domain` completo:** agregados `Order` (con líneas) e `Payment` (con `Refund`), `Client`, `Product`, `User`, snapshots, enums, máquina de estados, cálculo de totales, reglas de saldo, **sin dependencias externas** | **Tests de dominio** (xUnit): invariantes, transiciones, totales, snapshots, anulación/devolución | Reglas de negocio cubiertas por tests verdes; `Nina.Domain` sin referencias a EF/HTTP |
| **FASE 4** | Persistencia | **`Nina.Infrastructure/Persistence`:** `DbContext` + configuraciones + migración inicial (tablas §7), repositorios por agregado, **Unit of Work**, seed de admin | **Tests de integración de persistencia** (PostgreSQL real: local D-14) | Migración aplica en DB limpia; repos/UoW persisten y transaccionan correctamente |
| **FASE 5** | Application + API base | **`Nina.Application` + `Nina.Api` (base):** pipeline CQRS (mediador D-01), `ValidationBehavior`/`LoggingBehavior`/`UnitOfWorkBehavior`, contratos de error (ProblemDetails), paginación/ordenamiento, OpenAPI completo (UI D-02), CORS, rate limiting base. Sin endpoints de negocio aún | **Tests de Application** (handlers con mocks) + smoke test de la API | Pipeline de commands/queries operativo; errores y paginación responden según §12 |
| **FASE 6** | Autenticación y usuarios | `Nina.Application/Features/Auth` + endpoints de login/refresh/me, `PasswordHasher<TUser>` (PBKDF2), roles `Admin`/`Operator`, JWT, rate limit en login, protección global de endpoints | **Tests de auth:** login OK/fallido, 401 sin token, 403 por rol | Flujo login→recurso protegido→401 sin token→403 con rol insuficiente |
| **FASE 7** | Clientes y Productos | Módulos M2 y M3: Commands/Queries CRUD, validadores, endpoints, búsqueda y paginación | Unit + integración de ambos módulos | CRUD completo + búsqueda + paginación + desactivación |
| **FASE 8** | Pedidos | Módulo M4: creación con líneas, **snapshots de cliente/dirección/precios**, cálculo automático, máquina de estados, edición controlada, **cancelación** (D-03), historial de estados (D-09) | Unit (dominio) + integración (API) de pedidos | Totales correctos; transiciones inválidas rechazadas; snapshots históricos preservados ante cambios de cliente |
| **FASE 9** | Pagos | Módulo M5: **aggregate Payment**, pagos parciales con **método propio**, **anulación** (void) y **devolución** (refund) auditadas, saldo y `payment_status`, consistencia transaccional con el pedido (§5.7) | Unit + integración: pagos, anulaciones, devoluciones, concurrencia | Saldo siempre consistente; cobros brutos/devoluciones/netos cuadran; auditoría completa |
| **FASE 10** | Funcionalidad restante + Endurecimiento | Módulos M6/M7/M8: ventas, ingresos (5 indicadores §5.6), dashboard, informes con `[from,to)`/granularity/paginación/orden (D-06). **Cierre:** tests de integración end-to-end, cobertura, revisión de seguridad (PII, secretos), rate limiting general, `Dockerfile` listo, documentación de API final, pipeline CI/CD completo | **Suite completa** (unit + integración + e2e) en verde; cobertura objetivo definida | Cifras de informes cuadran con seed; checklist de seguridad + CI verde + docs actualizadas |

### Dependencias entre fases

```mermaid
graph LR
    F1[FASE 1 Auditoría ✅] --> F2[FASE 2 Andamiaje]
    F2 --> F3[FASE 3 Dominio]
    F3 --> F4[FASE 4 Persistencia]
    F4 --> F5[FASE 5 Application+API base]
    F5 --> F6[FASE 6 Autenticación]
    F6 --> F7[FASE 7 Clientes+Productos]
    F7 --> F8[FASE 8 Pedidos]
    F8 --> F9[FASE 9 Pagos]
    F9 --> F10[FASE 10 Informes+Endurecimiento]
```

---

## Resumen ejecutivo

### Hallazgos

1. **El repositorio está completamente vacío** (solo Git inicializado con remoto): no hay código, solución, Docker, tests, docs ni CI que reutilizar ni preservar más allá de la inicialización de Git.
2. **El entorno tiene .NET 8 (SDK 8.0.404), no .NET 10** — deberá instalarse el SDK 10 en la FASE 2 (aprobación D-15).
3. **Docker CLI 29.9.2 instalado pero daemon apagado**; **PostgreSQL 16 corriendo** localmente en el puerto 5432 (servicio automático) — base de datos disponible ya para desarrollo.
4. Toda la pila tecnológica solicitada (.NET 10, EF Core 10, Npgsql 10, FluentValidation 12, Serilog 11, OpenAPI oficial, xUnit v3) es **compatible y con versiones estables publicadas**; dos excepciones a gestionar: **MediatR cambió a licencia dual** (D-01) y **FluentValidation.AspNetCore está deprecado** (ya evitado en el diseño).
5. La arquitectura queda definida: **Clean Architecture en 4 proyectos, organización por módulos de negocio (Screaming), CQRS con Commands/Queries, Repository + UoW, Strategy solo donde hay comportamiento intercambiable real (agregación de informes; no para métodos de pago), DDD pragmático con agregados `Order` e `Payment` independientes**. Moneda **NIO (`C$`)**, zona horaria **`America/Managua`**, fechas en UTC con filtros `[from, to)`.

### Archivos generados

| Archivo | Descripción |
|---|---|
| `docs/fase-1-auditoria-arquitectura.md` | Informe de auditoría + revisiones técnicas 1.1, 1.2 y 1.3 (único entregable; §17, §18 y §19 documentan los ajustes) |

> No se modificó, eliminó ni sobrescribió ningún otro archivo. No se instalaron dependencias. No se implementó funcionalidad. No se crearon proyectos.

### Decisiones que requieren aprobación

- **Bloqueantes para la FASE 2:** **D-15** (instalar SDK .NET 10), **D-01** (mediador CQRS — recomendado `Mediator` MIT), **D-02** (UI OpenAPI — recomendado Scalar).
- **Resueltas en revisiones anteriores (requieren solo confirmación):** D-05 (NIO), D-10 (`America/Managua`), rediseño de D-03 (cancelar no toca pagos), D-16*(i)* (límite de devoluciones acumuladas — revisión 1.2, §18.4).
- **Pendientes para fases posteriores:** D-04, D-06, D-07, D-08, D-09, D-11, D-12, D-13, D-14, **D-16*(ii)*** (confirmar devoluciones en pedidos no cancelados — propuesta (y) en §18.6), **D-17** (autorización de anulaciones/devoluciones), **D-18** (pedidos gratuitos `total = 0` — revisión 1.3, §19.3).

---

## 17. Resolución de observaciones de la revisión técnica

Sección que documenta cada ajuste realizado en la revisión 1.1, su estado y las decisiones que siguen abiertas. **No se eliminó información válida del informe original:** lo que cambió se marcó como resuelto/sustituido, conservando el contexto.

### 17.1 Observación 1 — Métodos de pago (RESUELTA)

| Aspecto | Antes | Después |
|---|---|---|
| `payment_method` en `orders` | Presente en tabla, ER y reglas | **Eliminado** de `orders` (§5.3, §6.2, §7.1) |
| Método de pago del pedido | Un método por pedido | **Cada `Payment` tiene su `payment_method` propio**; un pedido admite pagos con métodos distintos (§5.5, §12.2) |
| Endpoint de pago | `RegisterPaymentCommand` sin método explícito | `RegisterPaymentCommand` **incluye `paymentMethod`** (§12.2) |

**Impacto en modelo de datos:** columna `payments.payment_method NOT NULL` con índice (`IX_payments_payment_method`).

### 17.2 Observación 2 — Cancelaciones, anulaciones y devoluciones (RESUELTA)

Tres operaciones diferenciadas en §5.4 con semántica, efectos y auditoría propios:

1. **Cancelación de pedido** → solo cambia estado; excluye de ventas; **no toca pagos**.
2. **Anulación de pago (`void`)** → registro incorrecto; excluye de cobros; conserva fila + motivo + autor.
3. **Devolución (`Refund`)** → dinero efectivamente recibido que se devuelve; **nueva entidad/tabla `refunds`** auditada (quién, cuándo, motivo, vinculada al pago).

Garantías incorporadas:
- El dinero recibido **no desaparece** de informes por cancelar el pedido (cobros brutos por `paid_at`; §5.6).
- Las devoluciones **restan en ingresos netos** (`neto = brutos − devoluciones`) y **incrementan** saldos pendientes (§5.6).
- Toda devolución/anulación es auditable y **nunca se borran filas**.

**Decisiones abiertas relacionadas:** **D-16** (¿devoluciones parciales? ¿solo al cancelar o también en pedidos activos? — *parcialmente resueltas en la revisión 1.2, ver §18.4/§18.6*), **D-17** (rol autorizado), actualización de **D-03** (opción recomendada ahora: (c) cancelar no toca pagos).

### 17.3 Observación 3 — Modelo de dominio: agregado Payment (RESUELTA)

- **`Payment` es ahora un aggregate root independiente** relacionado vía `OrderId`; `Refund` es hijo de `Payment` (§6.1, §6.3).
- **`Order` conserva** ser raíz de sus líneas (`OrderLine`) y snapshots; **ya no contiene pagos como hijos**.
- **Justificación** (§6.3): responsabilidades y ciclo de vida propios (pagos/anulaciones/devoluciones posteriores al cierre del pedido), tamaño/concurrencia separados.
- **Consistencia transaccional garantizada** (§5.7, §6.3): mismo `DbContext`/conexión; Unit of Work transacciona **ambos agregados** en una operación; validación de saldo dentro de la transacción; concurrencia optimista `row_version` en `orders`, `payments`; sin transacciones distribuidas (monolito con una sola BD).

### 17.4 Observación 4 — Snapshot del cliente (RESUELTA)

- Agregados al pedido: **`client_name_snapshot`, `client_phone_snapshot`, `delivery_address_snapshot`** (§5.2, §6.2, §7.1, NOT NULL).
- Regla explícita: cambios posteriores del cliente **no modifican** información histórica de pedidos (§5.2).
- `delivery_address` original renombrado a `delivery_address_snapshot` en el ER.

### 17.5 Observación 5 — Strategy Pattern (RESUELTA)

- **Eliminada** la propuesta `IPaymentMethodStrategy` por método de pago (§8.1, §10.2).
- **Criterio formal:** Strategy solo con **comportamiento intercambiable real** (§10.2).
- **Estrategias justificadas y retenidas:** (1) `IReportPeriodAggregationStrategy` (Day/Week/Month en informes), (2) `IPasswordHasher` como puerto sobre el hasher del framework.
- **Descritos explícitamente como NO Strategy:** métodos de pago (son `enum`), moneda única, cálculo de totales (fórmula fija). Se deja puerta a `IPaymentMethodBehavior` solo si aparece lógica real futura (YAGNI).

### 17.6 Observación 6 — Informes e ingresos (RESUELTA)

§5.6 redefine **cinco indicadores** con definición, criterio temporal, tratamiento de anulados y de devoluciones:

| Indicador | Campo temporal |
|---|---|
| Ventas registradas | `registered_at` (o base alternativa con D-06) |
| Cobros brutos recibidos | `paid_at` |
| Devoluciones | `refunded_at` |
| Ingresos netos recibidos | brutos − devoluciones (cada evento por su campo) |
| Saldos pendientes de cobro | snapshot al cierre + fechas de pedidos |

Reglas anti-duplicación/exclusión añadidas (una sola vez por evento, series separadas, anulados fuera de cobros, devoluciones nunca descuentan brutos).

### 17.7 Observación 7 — Moneda y fechas (RESUELTA)

| Parámetro | Valor fijado |
|---|---|
| Moneda | **NIO** (código ISO `NIO`, presentación `C$`), única; sin columna `currency` |
| Zona horaria | **`America/Managua`** |
| Persistencia | **UTC** (`timestamptz`) |
| Presentación/filtros | Conversión a `America/Managua` |
| Rangos de fecha | Intervalos **semiabiertos `[from, to)`** (§7.2, §12.1, §12.4) |

Actualizado en: §5.1, §6.1 (VO Money), §7.2, §12.1, §12.4. **D-05 y D-10 marcadas como RESUELTAS** en §15.

### 17.8 Observación 8 — Autenticación y usuarios (RESUELTA)

- §11.1: alcance de **emprendimiento pequeño** — sin OAuth/OIDC externo, sin tenants, sin reset por email en primeras fases; **roles mínimos `Admin` + `Operator`** (sin `Viewer` hasta necesidad real).
- §11.2: **recomendación firme `PasswordHasher<TUser>` de ASP.NET Core (PBKDF2)** como mecanismo de hash; sin hash propio ni MD5/SHA.

### 17.9 Observación 9 — Planificación en 10 fases (RESUELTA)

- §16 reescrito con **exactamente 10 fases** (1 auditoría + 9 de construcción) y sin contradicciones con §4.
- Separación explícita: **Dominio (F3) → Persistencia (F4) → Application+API base (F5) → Autenticación (F6) → Clientes/Productos (F7) → Pedidos (F8) → Pagos (F9) → Informes+Endurecimiento (F10)**; andamiaje en F2.
- Columna **"Pruebas"** por fase (pruebas continuas, no una fase aislada); F10 cierra con suite completa.
- Tabla de módulos §4 actualizada para coincidir con el plan (M0→F5, M1→F6, M2/M3→F7, M4→F8, M5→F9, M6/M7/M8→F10).

### 17.10 Observación 10 — Documentación (RESUELTA)

- Actualizado **únicamente** `docs/fase-1-auditoria-arquitectura.md`.
- **No se sobrescribió ningún otro informe** ni se eliminó información válida del original (los cambios se integraron in situ; lo sustituido queda documentado en esta sección).
- Diagramas Mermaid actualizados: ER (§6.2 con snapshots/Refunds y sin `payment_method` en orders; §7.3 con `refunds`), capas (§8.1/§8.2 con agregados `Order`/`Payment`), desglose de pedido (§12.5 con métodos distintos por pago y devolución), plan de fases (§16 con 10 fases).

### 17.11 Matriz de estado de decisiones

| ID | Estado |
|---|---|
| D-01 Mediador CQRS | ⏳ Pendiente (bloqueante F2) — recomendado `Mediator` MIT |
| D-02 UI OpenAPI | ⏳ Pendiente (bloqueante F2) — recomendado Scalar |
| D-03 Cancelación con pagos | 🔄 **Actualizada** — recomendación (c): cancelar no toca pagos; devolución explícita; requiere aprobación |
| D-04 Sobrepago | ⏳ Pendiente |
| D-05 Moneda | ✅ **Resuelta: NIO / `C$`** (confirmar) |
| D-06 Base de fechas de ventas | ⏳ Pendiente (antes de F10) |
| D-07 Número de pedido | ⏳ Pendiente (antes de F8) |
| D-08 Enums en PostgreSQL | ⏳ Pendiente (antes de F4) |
| D-09 Historial de estados | ⏳ Pendiente (antes de F8) |
| D-10 Zona horaria | ✅ **Resuelta: `America/Managua`** (confirmar) |
| D-11 Refresh tokens | ⏳ Pendiente (antes de F6) |
| D-12 Swagger/Scalar en prod | ⏳ Pendiente (antes de F5) |
| D-13 Borrado de clientes | ⏳ Pendiente (antes de F7) |
| D-14 Estrategia de tests | ⏳ Pendiente (antes de F4) |
| D-15 SDK .NET 10 | ⏳ Pendiente (bloqueante F2) |
| **D-16 Reglas de devoluciones** | 🔄 **Actualizada (1.2)** — *(i)* límite acumulado ✅ **resuelto** (§18.4); *(ii)* devoluciones en pedidos no cancelados: propuesta (y) aplicada, **pendiente de confirmación** (§18.6) |
| **D-17 Autorización de anulación/devolución** | ⏳ **Nuevo** — pendiente (antes de F9) |
| **D-18 Pedidos gratuitos (`total = 0`)** | ⏳ **Nuevo (1.3)** — pendiente (antes de F8); estado definido técnicamente como `Pagado` con evaluación ordenada (§19.3) |

---

## 18. Revisión técnica 1.2 — Consistencia financiera y transaccional

Sección que documenta cada corrección obligatoria de la revisión 1.2, las fórmulas definitivas, los ejemplos numéricos y las decisiones pendientes. **No se eliminó información válida del informe:** las definiciones anteriores quedan registradas como "Problema detectado / antes" en cada corrección (mismo criterio que §17). Los cambios también se aplicaron **in situ** en las secciones afectadas para que el documento no se contradiga a sí mismo. Sin código, sin dependencias, sin proyectos nuevos, sin iniciar la FASE 2.

### 18.1 Mapa de correcciones y fórmulas definitivas

| # | Corrección obligatoria | Detalle | Actualizado in situ en |
|---|---|---|---|
| 1 | Fórmula unificada del saldo pendiente | §18.2 | §5.5, §5.6 |
| 2 | `payment_status` después de una devolución | §18.3 | §5.3 |
| 3 | Devoluciones acumuladas ≤ importe original | §18.4 | §6.1, §6.2, §7.1, R13, D-16*(i)* |
| 4 | Bloqueo de anulación de pagos con devoluciones | §18.5 | §5.4, §7.1 |
| 5 | Devoluciones en pedidos no cancelados | §18.6 | §5.4, D-16*(ii)* |
| 6 | Comportamiento financiero de pedidos cancelados | §18.7 | §5.4, §5.6 |
| 7 | `row_version`: dominio ↔ tablas ↔ EF/PostgreSQL | §18.8 | §5.7, §6.2, §7.1, §7.2 |
| 8 | Operaciones financieras transaccionales y resistentes a concurrencia | §18.9 | §5.5, §5.7 |

**Fórmulas definitivas (revisión 1.2):**

```
pagos_activos(O)    = Σ amount de pagos de O con is_voided = false
devoluciones(O)     = Σ amount de devoluciones de O (siempre ⊆ pagos activos)
cobro_neto(O)       = pagos_activos(O) − devoluciones(O)                    ≥ 0
saldo_pendiente(O)  = max(0, total(O) − cobro_neto(O))
                    = max(0, total(O) − pagos_activos(O) + devoluciones(O))   [solo O no cancelado]
excedente(O)        = max(0, cobro_neto(O) − total(O))                       (solo con D-04 aprobado)

payment_status(O)   = SinPago    si cobro_neto = 0
                    = Parcial    si 0 < cobro_neto < total
                    = Pagado     si cobro_neto = total
                    = Excedente  si cobro_neto > total                        (solo con D-04 aprobado)

Invariante por pago:  refunded_total(p) = Σ refunds(p) ≤ amount(p)
                      refunded_total(p) > 0  ⇒  is_voided(p) = false

Período:
  ventas_registradas    = Σ total de pedidos NO cancelados
  cobros_brutos         = Σ amount de pagos activos (por paid_at; incluye pedidos cancelados)
  devoluciones_periodo  = Σ amount de devoluciones (por refunded_at)
  ingreso_neto          = cobros_brutos − devoluciones_periodo
  saldos_pendientes     = Σ_{O NO cancelado} saldo_pendiente(O)
  por_devolver (aux)    = Σ_{O cancelado} cobro_neto(O)
```

Variables: `O` = pedido, `p` = pago. Moneda única NIO (`C$`), 2 decimales, `decimal`/`numeric(12,2)`.

### 18.2 Corrección 1 — Fórmula unificada del saldo pendiente

**Problema detectado (revisión 1.1):** convivían dos fórmulas distintas:

| Origen | Fórmula anterior | Defecto |
|---|---|---|
| §5.5 | `saldo = total − Σ pagos_activos` | **Ignora devoluciones**: tras devolver dinero el saldo seguía en 0 aunque el dinero hubiera vuelto al cliente |
| §5.6 | `Σ (total pedidos no cancelados) − Σ pagos_activos + Σ devoluciones` | Sumatorias **globales sin scoping**: pagos/devoluciones de pedidos cancelados entraban en la misma suma que los de pedidos activos |

**Definición unificada:** para todo pedido `O`:

`saldo_pendiente(O) = max(0, total(O) − pagos_activos(O) + devoluciones(O))`

- Solo se presenta como "pendiente de cobro" en pedidos **no cancelados** (§18.7).
- El `max(0, …)` es una guarda: con D-04(a) (bloquear sobrepago) el saldo nunca es negativo; con D-04(b/c) el excedente se muestra aparte (`excedente`), **nunca** compensando saldos de otros pedidos.
- El indicador de período es la **suma de saldos por pedido**: `Σ_{O no cancelado} saldo_pendiente(O)`. Con D-04(a) equivale a `Σ total − Σ pagos + Σ devoluciones` restringido a pedidos no cancelados; si hubiera excedentes (D-04(b/c)) **no** equivale a la forma global expandida, por lo que se usa siempre la suma por pedido.
- La validación de un **nuevo pago** usa este mismo saldo: el dinero devuelto incrementa lo cobrable.

**Ejemplo numérico:** pedido con `total = C$ 1,500.00`:

| Evento | pagos_activos | devoluciones | cobro_neto | saldo | payment_status |
|---|---|---|---|---|---|
| Registro del pedido | 0.00 | 0.00 | 0.00 | 1,500.00 | `SinPago` |
| Pago A `C$ 1,000.00` (efectivo) | 1,000.00 | 0.00 | 1,000.00 | 500.00 | `Parcial` |
| Pago B `C$ 500.00` (transferencia) | 1,500.00 | 0.00 | 1,500.00 | **0.00** | `Pagado` |
| Devolución `C$ 300.00` sobre A | 1,500.00 | 300.00 | 1,200.00 | **300.00** | `Parcial` |
| Nuevo pago C `C$ 300.00` (permitido: saldo 300) | 1,800.00 | 300.00 | 1,500.00 | 0.00 | `Pagado` |

- Con la fórmula vieja de §5.5, tras la devolución: `1,500 − 1,500 = 0` → decía "saldo 0 / Pagado" con `C$ 300.00` reales por cobrar. **Inconsistencia corregida.**
- Con la fórmula vieja de §5.6, un pedido cancelado con pago `C$ 2,000.00` restaba en la sumatoria global de pagos (y su devolución sumaba) → **contaminaba** el saldo de los demás pedidos. Corregido: suma por pedido + exclusión total de cancelados.

### 18.3 Corrección 2 — `payment_status` después de una devolución

**Problema detectado:** `payment_status` (§5.3) se definía solo con `Σ pagos_activos`, sin considerar devoluciones — contradiciendo la regla de que las devoluciones incrementan el saldo pendiente.

**Definición definitiva:** `payment_status` se deriva de `cobro_neto = pagos_activos − devoluciones` (tabla definitiva en §5.3). Efectos por operación:

| Operación | Efecto en `cobro_neto` | Ejemplo de transición |
|---|---|---|
| Registrar pago | aumenta | `SinPago → Parcial`, `Parcial → Pagado` |
| Registrar devolución | **disminuye** | `Pagado → Parcial`, `Parcial → SinPago` (devolución total), `Excedente → Pagado` |
| Anular pago | disminuye (excluye el monto) | `Pagado → SinPago` (si era el único pago) |

- El recálculo ocurre **en la misma transacción** que registra el pago, la anulación o la devolución (§5.7, §18.9); `orders.payment_status` se actualiza siempre junto con el incremento de `orders.row_version`.
- `total` **nunca** cambia por una devolución: solo cambian `devoluciones`, `cobro_neto`, `payment_status` y `saldo`.
- `SinPago` no distingue "nunca pagó" de "pagó y se devolvió todo": ambos tienen `cobro_neto = 0`. El detalle vive en el historial de pagos/devoluciones (auditoría); si la vista lo necesita, se deriva de `Σ pagos_activos > 0` **sin** agregar un estado nuevo.

**Ejemplo numérico:** pedido con `total = C$ 1,000.00`:

1. Pago único `C$ 1,000.00` → `cobro_neto = 1,000` → **`Pagado`**, saldo `C$ 0.00`.
2. Devolución `C$ 250.00` (motivo válido) → `cobro_neto = 750` → **`Parcial`**, saldo `C$ 250.00`.
3. Devolución adicional `C$ 750.00` → acumulado del pago `1,000 ≤ 1,000` ✓ → `cobro_neto = 0` → **`SinPago`**, saldo `C$ 1,000.00`.
4. Una devolución que hiciera superar el monto del pago se rechaza (§18.4).

### 18.4 Corrección 3 — Devoluciones acumuladas ≤ importe original del pago

**Problema detectado:** el `CHECK amount <= payment.amount` de `refunds` (§7.1) controla **cada fila por separado**; dos devoluciones de `C$ 300.00` sobre un pago de `C$ 500.00` pasan el CHECK individualmente y acumulan `C$ 600.00 > C$ 500.00`. Además, el informe asumía el límite pero **no existía una capa que garantizara el acumulado**.

**Invariante definitiva:** para todo pago `p`: `Σ refunds(p) ≤ amount(p)` — las devoluciones **acumuladas** nunca superan el importe original.

**Capas de enforcement (defensa en profundidad):**

| Capa | Mecanismo | Momento |
|---|---|---|
| 1. Dominio | El agregado `Payment` valida `refunded_total + amount_nuevo ≤ amount` y lanza excepción de dominio (`422`) | Antes de persistir, dentro de la transacción |
| 2. Base de datos | Columna **`payments.refunded_total`** (suma mantenida en la misma transacción) + **`CHECK (refunded_total <= amount)`** — el CHECK de `refunds` es por fila y **nunca** puede ver otras filas; por eso el acumulado se materializa en `payments` | Última línea de defensa (si se viola → bug → `500`) |
| 3. Concurrencia | Toda devolución **actualiza `payments`** (`refunded_total` + `row_version`) en su transacción: devoluciones concurrentes del mismo pago serializan en esa fila (la segunda recibe conflicto → `409` → reintento y re-valida) | Escritura concurrente |

- El `CHECK` de `refunds` `amount <= payment.amount` se **conserva** como guarda barata por fila (no se eliminó protección previa).
- `refunded_total` solo puede ser > 0 en pagos activos (regla inversa en §18.5).

**Ejemplo numérico:** pago `p = C$ 500.00`:

| Intento | Acumulado resultante | Resultado |
|---|---|---|
| Devolución D1 `C$ 300.00` | 300.00 | ✅ Aceptada (`refunded_total = 300`) |
| Devolución D2 `C$ 150.00` | 450.00 | ✅ Aceptada (`refunded_total = 450`) |
| Devolución D3 `C$ 100.00` | 550.00 | ❌ Rechazada `422` (550 > 500) — capa 1 |
| Devolución D3′ `C$ 50.00` | 500.00 | ✅ Aceptada (límite exacto alcanzado) |
| Fila única de `C$ 600.00` | — | ❌ Rechazada (CHECK por fila + capa 1) |

### 18.5 Corrección 4 — Bloqueo de anulación de pagos que ya tienen devoluciones

**Problema detectado:** §5.4 regla 5 solo prohibía devolver sobre un pago anulado; **faltaba la regla inversa**: anular un pago con devoluciones rompería `cobro_neto ≥ 0` (los pagos activos dejarían de cubrir devoluciones ya registradas).

**Regla definitiva:** `VoidPaymentCommand` se **rechaza con `409`** si `payments.refunded_total > 0`. Código de error estable: `payment_has_refunds`.

**Mecanismos:**

| Capa | Mecanismo |
|---|---|
| Dominio | `Payment.Void()` lanza excepción de dominio si `RefundedTotal > 0` → `409` con mensaje de negocio |
| Application | Validación en el handler dentro de la misma transacción (lectura en curso) |
| Base de datos | **`CHECK (refunded_total = 0 OR NOT is_voided)`** en `payments`: anulado ⇒ sin devoluciones; y al intentar `refunded_total > 0` exige `is_voided = false` (tampoco se puede devolver sobre un pago anulado — la regla 5 original, ahora también en BD) |

**Semántica que justifica la regla (void ≠ refund):**

- **Anular** = "este pago no existió / no corresponde" → no hubo dinero real que devolver → no tiene (ni puede tener) devoluciones → void posible.
- **Devolver** = "este dinero sí entró y sale del negocio" → el pago es histórico real → **no se anula jamás**; su corrección es la propia devolución.
- Un pago devuelto por completo (`refunded_total = amount`, `cobro_neto = 0`) permanece **activo** en auditoría; no distorsiona ingresos netos ni saldos.

**Ejemplo numérico:** pago `C$ 800.00` con devolución previa `C$ 200.00` (`refunded_total = 200`) → `POST /api/v1/payments/{id}/void` → **`409 Conflict`** (`payment_has_refunds`). Los `C$ 200.00` ya salieron del negocio: anular el pago borraría del sistema una salida de dinero real. Ninguna de las 3 capas permite persistir `is_voided = true` con `refunded_total > 0`.

### 18.6 Corrección 5 — Devoluciones en pedidos no cancelados

**Problema detectado:** D-16 dejaba abierta la pregunta "¿solo al cancelar o también en pedidos activos?" sin definir un comportamiento por defecto para la implementación.

**Regla adoptada (propuesta de la revisión 1.2):** se **permiten devoluciones en pedidos no cancelados** cuando exista un **motivo válido**, **sin obligar a cancelar el pedido**:

- `reason NOT NULL` (§7.1) — motivo obligatorio y auditado.
- Rol `Admin` (D-17).
- El pedido **conserva su `order_status`** (p. ej. sigue `Entregado`); cancelar o no es una decisión **independiente** de devolver dinero.
- Aplica en cualquier estado del pedido (incluidos `Entregado` y `Cancelado` — sobre cancelados, devolver es el flujo natural, §18.7).

**Casos de uso:** ajustes por productos dañados/incorrectos, descuentos retroactivos acordados, corrección de un cobro excesivo detectado después de la entrega — ninguno requiere cancelar una venta que sí ocurrió.

**Decisión pendiente (D-16*(ii)*):** requiere confirmación del propietario del negocio.

| Opción | Descripción | Consecuencia |
|---|---|---|
| (x) | Devolver **solo** al cancelar el pedido | Obliga a cancelar ventas válidas por un simple ajuste; se pierde la serie de ventas del período |
| **(y) — propuesta aplicada** | Devolver **con motivo válido sin cancelar** (motivo `NOT NULL` + rol `Admin`) | Ajustes reales sin distorsionar estados; todo auditado |

**Recomendación: (y).** El documento asume (y) como comportamiento vigente (§5.4 regla 6). Si el propietario eligiera (x), el cambio es local (§5.4 regla 6 + este apartado): las fórmulas de §18.2–18.4 son independientes de esta decisión.

**Ejemplo numérico:** pedido `Entregado` con `total = C$ 1,200.00` pagado completo → el cliente devuelve productos por `C$ 200.00` con motivo "producto en mal estado" → `RegisterRefund` aceptado; el pedido **sigue `Entregado`**; `cobro_neto = C$ 1,000.00`; saldo `C$ 200.00`; `payment_status = Parcial`; las ventas registradas del período **siguen en `C$ 1,200.00`** (las devoluciones no tocan ventas, §5.6); el ingreso neto del período resta `C$ 200.00`.

### 18.7 Corrección 6 — Comportamiento financiero de pedidos cancelados

**Problema detectado:** no estaba definido qué indicadores incluían pagos de pedidos cancelados; la fórmula global vieja de saldo podía presentar un pedido cancelado como "por cobrar" o contaminar el saldo de otros pedidos.

**Reglas definitivas:**

| Indicador / operación | Tratamiento de pedidos cancelados |
|---|---|
| Ventas registradas | **Excluidos** (§5.6 — ya era así, se conserva) |
| **Saldos pendientes de cobro** | **Excluidos por completo** (ni su total, ni sus pagos, ni sus devoluciones entran en la suma) |
| Cobros brutos | **Incluidos** (el dinero sí entró — regla conservada) |
| Devoluciones del período | **Incluidas** (salida de dinero real) |
| Ingresos netos | Se afectan vía `cobros_brutos − devoluciones` (sin cambio) |
| Indicador auxiliar **`por_devolver`** | `Σ cobro_neto` de pedidos cancelados: dinero retenido que **debe devolverse** al cliente (no es un cobro pendiente) |
| Registrar pagos nuevos | **Rechazado** (`409`/`422`) — §5.4 regla 7 |
| Registrar devoluciones | **Permitido** (flujo natural: devolver lo cobrado) |
| Anular pagos | **Permitido** si no tiene devoluciones (corrección de registro) |
| `payment_status` del pedido cancelado | **Se mantiene recalculado** (auditoría/coherencia), pero el pedido no aparece en indicadores de pendientes |

- Un pedido cancelado **nunca** se presenta como saldo pendiente de cobro ordinario: al cliente no se le debe cobrar nada; si el negocio retiene dinero, está en deuda **con** el cliente (`por_devolver`), no al revés.
- `por_devolver` es **auxiliar** (no integra los cinco indicadores de §5.6/§17.6); podrá exponerse en dashboard/informes en la FASE 10.

**Ejemplo numérico:** pedido `C-05` cancelado con `total = C$ 2,000.00`, un pago activo de `C$ 2,000.00` y una devolución previa de `C$ 500.00`:

| Indicador | Valor | Nota |
|---|---|---|
| Ventas registradas | `C$ 0.00` (excluido) | |
| Saldos pendientes de cobro | `C$ 0.00` (excluido) | Con la fórmula vieja global su pago restaba y su devolución sumaba: **contaminaba** el saldo de los demás pedidos |
| Cobros brutos (período) | incluye `C$ 2,000.00` | Dinero real recibido |
| Devoluciones (período) | incluye `C$ 500.00` | Dinero real devuelto |
| `por_devolver` (auxiliar) | `2,000 − 500 = C$ 1,500.00` | Lo que el negocio aún debe devolver |
| `payment_status` | `Parcial` (`cobro_neto 1,500 < 2,000`) | Solo informativo; no genera cobro |

### 18.8 Corrección 7 — `row_version`: modelo de dominio ↔ tablas ↔ EF Core/PostgreSQL

**Problema detectado:** §5.7 declaraba concurrencia optimista en "`orders` y `payments`/`refunds`", pero `refunds` **no tiene** `row_version` ni en el modelo de dominio (§6.2) ni en la tabla (§7.1); además **nunca se definió la estrategia concreta de EF Core/PostgreSQL** (¿quién incrementa el contador?, ¿qué SQL se genera?, ¿qué pasa en el conflicto?).

**Alineación definitiva:**

| Capa | `Order` | `Payment` | `Refund` |
|---|---|---|---|
| Modelo de dominio (§6.2) | `int RowVersion` | `int RowVersion` | **sin propiedad** — append-only |
| Tablas (§7.1, §7.2) | `row_version integer NOT NULL DEFAULT 0` | `row_version integer NOT NULL DEFAULT 0` | **sin columna** (append-only) |
| EF Core | `IsConcurrencyToken()` | `IsConcurrencyToken()` | no aplica |
| Estrategia | `UPDATE … WHERE id = @id AND row_version = @original`; 0 filas → conflicto → `409` | igual | serialización vía la fila `payments` (§18.4) |

**Estrategia EF Core/PostgreSQL (definitiva):**

1. **Columna:** `row_version integer NOT NULL DEFAULT 0` en `orders` y `payments` (visible en BD, auditable en SQL, portable).
2. **Mapeo:** propiedad `RowVersion` marcada como `IsConcurrencyToken()`; `ValueGeneratedOnAdd` → las inserciones arrancan en `0`.
3. **Incremento centralizado:** un `SaveChangesInterceptor` (en `Nina.Infrastructure`, invocado por el Unit of Work) incrementa `RowVersion = OriginalValue + 1` en **cada entrada modificada** de `Order`/`Payment` antes de generar el SQL. Un solo punto de mantenimiento: ningún handler incrementa a mano y ningún path de escritura se salta el incremento. **Precisión (revisión 1.3, §19.2):** "modificada" no basta — si `payment_status` no cambia de valor, EF mantiene `Order` en `Unchanged` y **no hay UPDATE**; por eso las operaciones financieras fuerzan además la **participación explícita** del pedido (touch de `row_version`) antes del `SaveChanges`.
4. **SQL generado (Npgsql):** el provider emite `UPDATE … SET …, row_version = @nuevo WHERE … AND row_version = @original` (compara el valor original del token).
5. **Conflicto:** 0 filas afectadas → `DbUpdateConcurrencyException` → **rollback** → `409 Conflict` (ProblemDetails, código estable, con indicación de reintentar).
6. **`refunds` sin `row_version`:** las devoluciones solo se insertan (nunca se actualizan ni se borran — §7.2); un token no aportaría protección. Toda carrera sobre invariantes de devolución se serializa en la fila del **pago** (§18.4 capa 3) y toda carrera de saldo en la fila del **pedido** (§18.9).

**Alternativa considerada y descartada:** usar la columna de sistema `xmin` de PostgreSQL (`UseXminAsConcurrencyToken()`, sin columna explícita ni interceptor). Es válida y se descarta porque: (a) el modelo de dominio y las tablas ya están documentados con `row_version` explícito; (b) la columna visible facilita auditoría y debugging directo en SQL; (c) el interceptor centralizado es una pieza única y testeable. Si en la FASE 2 se prefiriera `xmin`, el cambio sería de infraestructura + diagramas, **sin tocar reglas de negocio**.

### 18.9 Corrección 8 — Operaciones financieras transaccionales y resistentes a concurrencia

**Principio:** toda operación financiera se ejecuta **en una sola transacción de base de datos** (Unit of Work / `UnitOfWorkBehavior`, §10.3) que valida, muta **todos** los agregados afectados y confirma; cualquier fallo (regla de negocio o concurrencia) produce **rollback completo** — nunca quedan parcialidades.

**Receta por operación:**

```
BEGIN
  1. Leer agregados en curso (Payment, Order) dentro de la transacción
  2. Validar reglas de negocio + invariantes + estados (contra los datos leídos)
  3. Mutar: INSERT/UPDATE de filas + recalcular derivados (payment_status, refunded_total)
  4. Incrementar row_version de TODOS los agregados modificados **o participantes** (touch explícito del pedido — §19.2)
COMMIT          → si DbUpdateConcurrencyException: ROLLBACK → 409 (reintentar)
```

**Cuál `row_version` se incrementa en cada operación (obligatorio):**

| Command | Agregados leídos | Cambios en la transacción | `row_version` incrementado |
|---|---|---|---|
| `RegisterPayment` | `Order` | INSERT `payments` (arranca en 0); UPDATE `orders` (`payment_status`) | `orders` |
| `VoidPayment` | `Payment` + `Order` | UPDATE `payments` (`is_voided`, `void_reason`); UPDATE `orders` (`payment_status`) | `payments`, `orders` |
| `RegisterRefund` | `Payment` + `Order` | INSERT `refunds`; UPDATE `payments` (`refunded_total`); UPDATE `orders` (`payment_status`) | `payments`, `orders` |
| `CancelOrder` | `Order` | UPDATE `orders` (`order_status`; **pagos intactos**) | `orders` |
| `ChangeOrderStatus` | `Order` | UPDATE `orders` (`order_status`) | `orders` |

- **Por qué se incrementa `orders.row_version` aunque `payment_status` no cambie de valor:** el incremento es el mecanismo de **serialización** de la validación de saldo. Dos pagos concurrentes que leyeron el mismo saldo no pueden confirmar ambos: el segundo falla el `UPDATE` de `orders` → `409` → reintento → relee el saldo ya actualizado y valida de nuevo. **Mecanismo garantizado (revisión 1.3):** participación explícita vía touch de la propiedad de concurrencia antes del `SaveChanges` — §19.2 (sin ella, `Order` quedaría `Unchanged` y no habría `UPDATE`).
- **Por qué se incrementa `payments.row_version` en devoluciones:** serializa el invariante `Σ refunds ≤ amount` entre devoluciones concurrentes del mismo pago (§18.4 capa 3).
- **Validar-then-escribir con token:** las validaciones se hacen sobre lecturas dentro de la transacción (pueden quedar viejas respecto a otra transacción aún no confirmada); el conflicto de `row_version` al escribir descarta **el intento completo** (rollback), por lo que una validación basada en datos viejos nunca se persiste.
- **Aislamiento:** `READ COMMITTED` (default de PostgreSQL) **suficiente** con los tokens optimistas anteriores; no se requiere `SERIALIZABLE` ni bloqueos pesimistas (`SELECT … FOR UPDATE`) — se descartan por simplicidad (YAGNI).
- **Sin transacciones distribuidas:** todos los agregados viven en el mismo esquema PostgreSQL, misma conexión, mismo `DbContext` (§6.3).
- **Reintento:** el endpoint devuelve `409` con código estable; cualquier reintento (cliente o una única re-ejecución interna) relee y re-valida todo desde cero.

**Ejemplos de carrera (numéricos):**

1. **Dos devoluciones simultáneas** de `C$ 300.00` sobre un pago de `C$ 500.00` sin devoluciones previas: ambas transacciones leen `refunded_total = 0` y validan `300 ≤ 500`; T1 confirma (`refunded_total = 300`, `row_version = n+1`); T2 intenta `UPDATE payments … WHERE row_version = n` → 0 filas → `DbUpdateConcurrencyException` → rollback → `409` → reintento: `300 + 300 = 600 > 500` → rechazo `422`. **Nunca** persiste `C$ 600.00`.
2. **Dos pagos simultáneos** de `C$ 700.00` sobre un pedido con saldo `C$ 1,000.00` (D-04(a)): T1 confirma y deja saldo `C$ 300.00`; T2 falla el `UPDATE orders … WHERE row_version` → `409` → reintento → `700 > 300` → rechazo. **Nunca** se produce sobrepago.
3. **Anulación vs devolución** sobre el mismo pago: ambas actualizan `payments` → serializan; si gana la devolución, la anulación ve `refunded_total > 0` → `409`; si gana la anulación, la devolución ve `is_voided = true` → rechazo (§18.5).
4. **Cancelar vs pagar** el mismo pedido: serializan en `orders`; si gana la cancelación, el pago se rechaza (pedido cancelado); si gana el pago, la cancelación procede y **el pago se conserva** (§5.4).

### 18.10 Reglas conservadas (verificación)

| Regla que debe conservarse | ¿Se conserva? | Dónde queda garantizada |
|---|---|---|
| Cancelar un pedido no anula sus pagos | ✅ | §5.4 (tabla + regla 4), §18.7 (`CancelOrder` solo toca `orders`) |
| Anular un pago incorrecto no equivale a devolver dinero | ✅ | §5.4 tabla (void = registro incorrecto, sin salida de dinero), §18.5 |
| Una devolución representa dinero efectivamente entregado al cliente | ✅ | §5.4 tabla (refund = salida de dinero), §18.6 |
| Los cobros brutos no se reducen por registrar una devolución | ✅ | §5.6 (fila cobros brutos) + §18.7 (cancelados siguen contando) |
| Los ingresos netos se calculan restando devoluciones | ✅ | §5.6, §18.1 (fórmulas de período) |
| Pagos y devoluciones conservan su historial y auditoría | ✅ | §5.4 regla 3, §7.2 (nunca se borran), `refunds` append-only (§18.8) |
| No se incorporan inventario, costos de producción ni gastos | ✅ | §3 (excluido) — sin cambios en la revisión 1.2 |
| Se mantiene la arquitectura de cuatro proyectos y el plan de diez fases | ✅ | §8, §9, §16 (§16 solo refleja el estado de aprobación de la FASE 1) |
| Moneda única NIO, tz `America/Managua`, rangos `[from,to)` | ✅ | §5.1, §7.2, §12 — sin cambios |
| D-03: cancelar no toca pagos; devolución explícita y auditable | ✅ | §5.4, §18.7 |

### 18.11 Decisiones pendientes tras la revisión 1.2

| ID | Estado tras 1.2 | Detalle |
|---|---|---|
| **D-16*(i)* — límite de devoluciones** | ✅ **Resuelta (opción (b))** | Acumulado ≤ monto del pago, enforced en 3 capas (§18.4). Requiere solo confirmación. |
| **D-16*(ii)* — devoluciones en pedidos no cancelados** | ⏳ **Pendiente del propietario del negocio** | Opciones: (x) solo al cancelar / **(y) permitir con motivo válido sin cancelar — propuesta aplicada y recomendada** (§18.6). Necesaria antes de la FASE 9. |
| **D-04 — sobrepago** | ⏳ Pendiente (antes de F9) | Impacto acotado por la revisión 1.2: el saldo usa `max(0,…)` y `excedente` está definido, por lo que el documento es consistente **con cualquier opción**; con (a) por defecto no hay excedentes. |
| **D-17 — rol de anulaciones/devoluciones** | ⏳ Pendiente (antes de F9) | Recomendación vigente: solo `Admin` (coherente con §18.5/§18.6). |
| **D-15, D-01, D-02** | ⏳ Bloqueantes de la FASE 2 | Sin cambios (SDK .NET 10, mediador CQRS, UI OpenAPI). |

Ninguna corrección de la revisión 1.2 abre un nuevo bloqueante para la FASE 2; las pendientes de D-16*(ii)*, D-17 y D-04 son requisitos previos a la **FASE 9**.

### 18.12 Restricciones cumplidas

- ✅ **Sin implementación de código** (solo documentación).
- ✅ **Sin instalación de dependencias.**
- ✅ **Sin creación de proyectos.**
- ✅ **Sin iniciar la FASE 2.**
- ✅ **Solo se modificó** `docs/fase-1-auditoria-arquitectura.md`.
- ✅ **No se eliminó información válida:** cada definición anterior queda registrada en los apartados "Problema detectado" de §18.2–18.8 (criterio análogo a §17); las decisiones D-01…D-17 se conservan (D-16 actualizada **con sus opciones y recomendación**, no eliminada).
- ✅ **Decisiones de negocio** documentadas como pendientes con opciones y recomendación: D-16*(ii)* (§18.6); en el mismo criterio siguen D-04 y D-17.

---

## 19. Revisión técnica 1.3 — Corrección final de concurrencia optimista en operaciones financieras

Sección que documenta el problema de la concurrencia optimista detectado en §18.8/§18.9, la solución concreta elegida, las pruebas de integración previstas y la precisión sobre pedidos con `total = 0`. **No se modificaron las reglas financieras aprobadas en §18** (fórmulas, invariantes, semántica void/refund y tratamiento de cancelados intactos): solo se precisó la mecánica técnica de `row_version` (§18.8(3), §18.9 — con punteros a esta sección) y se añadió la desambiguación de `payment_status` para `total = 0` (§5.3). Sin código, sin dependencias, sin proyectos nuevos, sin iniciar la FASE 2.

### 19.1 Problema detectado — `Unchanged` no genera `UPDATE`

§18.8(3) establecía que el `SaveChangesInterceptor` incrementa `RowVersion` "en cada entrada **modificada**" de `Order`/`Payment`. El detalle crítico: EF Core solo genera un `UPDATE` para entidades cuyas propiedades **cambiaron de valor**. En operaciones financieras habituales, `payment_status` recalculado **coincide** con el valor anterior (muy frecuente: `Parcial → Parcial`). En ese caso:

1. El handler no cambia ningún valor de `Order` → EF la mantiene en estado **`Unchanged`**.
2. El interceptor no la incrementa (no está "modificada") y **no se genera ningún `UPDATE` de `orders`**.
3. `orders.row_version` **no cambia** → no hay token nuevo que comparar → **no puede producirse** `DbUpdateConcurrencyException`.
4. Dos operaciones concurrentes que leyeron el mismo saldo **confirman ambas** → exactamente la pérdida de la garantía de serialización descrita en §18.9.

| Operación | ¿`Order` cambia de valor necesariamente? | Riesgo sin la corrección |
|---|---|---|
| `RegisterPayment` | No: `payment_status` suele quedar igual (`Parcial → Parcial`) | Sin `UPDATE` del pedido → sin serialización de saldo → **sobrepago posible** |
| `RegisterRefund` | No: `payment_status` suele quedar igual | Sin serialización vía pedido (el bump de `payments` sí está garantizado porque `refunded_total` cambia) |
| `VoidPayment` | Generalmente sí (`Pagado → SinPago`), pero no garantizado (`Parcial → Parcial`) | Mismo hueco cuando el estado no cambia |
| `CancelOrder` / `ChangeOrderStatus` | Siempre (`order_status` cambia) | Sin riesgo; se unifican al mismo mecanismo por consistencia |

**Ejemplo de fallo (escenario T2 de §19.4):** pedido `total = C$ 1,000.00`, pago previo `C$ 500.00` (`Parcial`, saldo `C$ 500.00`). Dos pagos concurrentes de `C$ 400.00`: ambos validan `400 ≤ 500` contra la misma lectura; sin `UPDATE` del pedido no hay conflicto → **ambos persisten** → `Σ pagos = C$ 1,300.00 > C$ 1,000.00` (sobrepago no detectado), inconsistente con §18.1.

### 19.2 Solución elegida — participación explícita obligatoria ("touch" del agregado Order)

Mecanismo centralizado en **dos piezas complementarias** (más el Unit of Work), que garantizan el `UPDATE` del pedido **sin** incrementos duplicados:

**Pieza 1 — Participación explícita (Application / Infrastructure):**

- Helper **único** centralizado en `Nina.Infrastructure` (extensión sobre `DbContext`, invocado por los handlers): `EnsureOrderVersionBump(order)` que ejecuta `Entry(order).Property(o => o.RowVersion).IsModified = true`.
- EF Core marca la entidad como `Modified` cuando una de sus propiedades se marca `IsModified` (comportamiento documentado del change tracker): la entidad pasa de `Unchanged` a `Modified` y el `UPDATE` se genera **aunque ningún otro valor haya cambiado**; el `SET` incluye únicamente `row_version`.
- El helper **no asigna valores**: solo declara participación. El incremento es trabajo exclusivo del interceptor → **no puede haber doble incremento por esta vía**.
- Es **idempotente**: marcar dos veces en el mismo `SaveChanges` equivale a una (un solo flag).
- **Obligatorio** en los handlers `RegisterPayment`, `VoidPayment` y `RegisterRefund` antes de `SaveAsync` (paso fijo del flujo); en `CancelOrder`/`ChangeOrderStatus` el pedido ya es `Modified` y el touch es redundante pero inofensivo (se llama por uniformidad).

**Pieza 2 — Incremento (interceptor + Unit of Work):**

- En `SavingChanges`, para cada entrada `Order`/`Payment` con estado `Modified` (incluidas las marcadas solo por el touch): **guard de una sola vez** — si `RowVersion.CurrentValue == OriginalValue` → `CurrentValue = OriginalValue + 1`. Si el valor ya fue incrementado en este pase (o por un hipotético llamado duplicado), se omite → **exactamente +1**.
- El Unit of Work ejecuta **un solo `SaveChanges` por operación** → un solo paso del interceptor → sin incrementos repetidos por la misma operación.
- Npgsql genera `UPDATE orders SET …, row_version = @nuevo WHERE id = @id AND row_version = @original`; **0 filas** → `DbUpdateConcurrencyException` → rollback → `409`.

**Secuencia garantizada por operación financiera:**

```
Handler: validar → mutar → EnsureOrderVersionBump(order)   [participación]
   ↓
UnitOfWorkBehavior: un solo SaveAsync
   ↓
SavingChanges (interceptor): RowVersion = OriginalValue + 1  [guard: solo si == OriginalValue]
   ↓
Npgsql: UPDATE ... WHERE row_version = @original   →  0 filas = conflicto = rollback + 409
```

**Garantías por command (requisito de la revisión 1.3):**

| Command | Participación forzada | `orders.row_version` | `payments.row_version` | Notas |
|---|---|---|---|---|
| `RegisterPayment` | touch obligatorio del `Order` | **+1 garantizado** | no aplica (INSERT arranca en `0`) | Aunque `payment_status` no cambie |
| `VoidPayment` | touch del `Order`; `Payment` ya `Modified` (`is_voided`, `void_reason`) | **+1 garantizado** | **+1 garantizado** | Aunque `payment_status` no cambie |
| `RegisterRefund` | touch del `Order`; `Payment` ya `Modified` (`refunded_total`) | **+1 garantizado** | **+1 garantizado** | Aunque `payment_status` no cambie |
| `CancelOrder` / `ChangeOrderStatus` | `Order` ya `Modified` (`order_status`); touch redundante e idempotente | **+1 garantizado** | no aplica | Pagos intactos (D-03) |

- **Exactamente +1** por operación **exitosa** por agregado participante (nunca +2): guard del interceptor + un solo `SaveChanges` + flag idempotente.
- **+0** en la transacción perdedora (rollback completo).
- **No depende** de que EF detecte automáticamente cambios en otras propiedades.
- Si un handler olvida el touch, lo detectan las pruebas de §19.4 (T1, T2 y T3 fallan sin touch): la suite de integración es la red de seguridad ante refactorizaciones futuras.

**Alternativas evaluadas:**

| # | Alternativa | Decisión | Motivo |
|---|---|---|---|
| **A** | **Touch de la propiedad de concurrencia** (`IsModified = true` + guard del interceptor) | ✅ **Elegida** | Determinista (no depende de reloj ni de otros cambios), quirúrgico (solo `row_version` en el `SET`), idempotente, sin dobles incrementos, encaja con interceptor + UoW existentes |
| B | Cambiar siempre `updated_at` (u otro campo de marca) para forzar detección | ❌ Descartada | Depende del reloj: dos escrituras en el mismo tick producen el mismo valor → sin cambio detectado → el hueco vuelve; agrega columna innecesaria |
| C | `UPDATE` crudo de bump (`ExecuteUpdate`: `row_version = row_version + 1`) | ❌ Descartada | El `RowVersion` en memoria queda desfasado respecto a la BD → el `UPDATE` posterior del interceptor usaría un token viejo y se auto-conflictúa; sale del flujo del interceptor/UoW; riesgo de +2 (BD y memoria) |
| D | Marcar toda la entidad (`entry.State = Modified`) | ❌ Descartada | `UPDATE` con **todas** las columnas (`total`, snapshots, …): superficie de escritura mayor sin necesidad y oculta la intención; el flag por propiedad es quirúrgico y explícito |

> **Nota EF Core:** la opción A usa el comportamiento documentado del change tracker (marcar `IsModified` en una propiedad de una entidad `Unchanged` la transiciona a `Modified`). No requiere paquetes ni APIs nuevas.

### 19.3 Precisión — pedidos con `total = 0`

**Problema detectado:** `products.unit_price >= 0` (§7.1) permite precio `0`, por lo que un pedido puede tener `total = 0` (productos gratuitos, regalos, compensaciones). Con la definición previa de §5.3, `SinPago` (`cobro_neto = 0`) y `Pagado` (`cobro_neto = total = 0`) eran **simultáneamente ciertas** → condición ambigua cuyo resultado dependía del orden de evaluación (no especificado).

**Resolución técnica (aplicada en §5.3):** evaluación **ordenada** de `payment_status` — gana la primera condición que se cumpla:

| Orden | Condición | Estado |
|---|---|---|
| 1 | `cobro_neto > total` | `Excedente` (requiere D-04) |
| 2 | `cobro_neto = total` | `Pagado` ← **incluye `total = 0` con `cobro_neto = 0`** |
| 3 | `0 < cobro_neto < total` | `Parcial` |
| 4 | `cobro_neto = 0` (con `total > 0`) | `SinPago` |

Consecuencias para un pedido `total = 0` (bajo D-04(a)):

- `saldo = max(0, 0 − 0 + 0) = 0` → **no se admiten pagos > 0** (validación de saldo) → `cobro_neto` permanece `0` → estado estable **`Pagado`** ("nada que cobrar").
- El pedido **no** aparece en colas ni indicadores de "sin pagar"/pendientes de cobro (coherente con §5.6/§18.7).
- Sin pagos, sin devoluciones, sin excedente posible → ninguna rama posterior lo desestabiliza.

**Decisión pendiente del propietario — D-18:** ¿se **permiten** pedidos gratuitos (`total = 0`)? La resolución anterior define *cuál es su estado si existen*; la D-18 decide *si se crean*.

| Opción | Descripción | Evaluación |
|---|---|---|
| **(a) — recomendada** | Permitir `total = 0`; estado `Pagado` por evaluación ordenada (ya definida) | Sin nuevo enum, sin cambios en fórmulas/filtros; los pedidos gratuitos no ensucian colas de impagos |
| (b) | Permitir `total = 0` con estado `SinPago` | ❌ Los pedidos gratuitos aparecerían **eternamente** como "sin pagar" y en saldos pendientes (0 ≠ acreencia real) |
| (c) | Prohibir: validar `total > 0` al crear el pedido | Bloquea usos legítimos (regalos, pedidos de cortesía, compensaciones); requeriría una regla nueva de negocio |
| (d) | Nuevo estado `SinCargo`/`NoAplica` | Más explícito, pero exige tocar el `enum`, la tabla de §5.3, fórmulas, filtros de informes e indicadores — complejidad no justificada (YAGNI) |

**Recomendación: (a).** Necesaria su confirmación antes de la **FASE 8** (creación de pedidos).

### 19.4 Pruebas de integración especificadas (concurrencia)

**Condiciones comunes:** PostgreSQL real (D-14: local en dev, Testcontainers en CI); **dos contextos/conexiones independientes** por escenario con barrera de sincronización (`Task.WhenAll` + gate) para forzar el solapamiento; ejecución prevista en la **FASE 9** (mecanismo de §19.2 implementado desde FASE 4/5). Asertaciones comunes a los cinco escenarios:

- **A1 — Rollback completo del perdedor:** ninguna fila nueva ni actualizada de la transacción fallida persiste.
- **A2 — Estado final consistente** con §18.1 (saldo, `payment_status`, `refunded_total`, invariantes de §18.4/§18.5).
- **A3 — `row_version` exacto:** **+1** por operación financiera **exitosa** por agregado participante, **0** en las perdedoras. Incluye la asertación central: `orders.row_version` incrementa **aunque `payment_status` no cambie de valor**.
- **A4 — Conflicto explícito:** el perdedor termina en `DbUpdateConcurrencyException` → `409` (o rechazo de regla `422` tras reintento); **nunca** un commit silencioso con datos leídos viejos.

| # | Escenario | Setup | Operaciones concurrentes | Resultado esperado | Verificaciones clave |
|---|---|---|---|---|---|
| **T1** | Dos pagos simultáneos con saldo insuficiente para ambos | `total = C$ 1,000.00`, sin pagos (`SinPago`, saldo 1,000) | Pago `C$ 700.00` ∥ pago `C$ 700.00` | **Uno** confirma; el otro `409` (conflicto de `orders.row_version`) → reintento → `700 > 300` → `422` | 1 fila en `payments`; `Σ pagos = 700`; saldo 300; `Parcial`; `orders.row_version = +1`; A1/A4 del perdedor |
| **T2** | Dos pagos parciales simultáneos que mantienen el mismo `payment_status` **(prueba central de §19.2)** | `total = C$ 1,000.00`, pago previo `C$ 500.00` → `Parcial`, saldo 500 | Pago `C$ 400.00` ∥ pago `C$ 400.00` (ambos validan con saldo 500; el ganador deja saldo 100) | **Uno** confirma (`Parcial → Parcial`: **el valor no cambia**); el otro `409` → reintento → `400 > 100` → `422` | 1 pago nuevo; `Σ pagos = 900`; saldo 100; `Parcial` antes y después; **`orders.row_version = +1` pese al estado sin cambios** (fallaría con `Order` en `Unchanged`); A1. **Variante de control:** montos `200 ∥ 200` (ambos caben) → ambos confirman, `orders.row_version = +2` (un incremento por operación, sin duplicados) |
| **T3** | Dos devoluciones simultáneas que acumuladas superarían el importe original | `total = C$ 1,000.00`; pago `C$ 500.00` (`refunded_total = 0`, `Parcial`) | Devolución `C$ 300.00` ∥ devolución `C$ 300.00` | Una confirma (`refunded_total = 300`); la otra `409` (conflicto de `payments.row_version`) → reintento → `600 > 500` → `422` | 1 fila en `refunds`; `refunded_total = 300 ≤ 500`; `payments.row_version = +1`; **`orders.row_version = +1` con `payment_status` sin cambios** (`Parcial → Parcial`, `cobro_neto 500 → 200`); saldo final `800`; A1 |
| **T4** | Anulación concurrente con devolución sobre el mismo pago | `total = C$ 1,000.00`; pago `C$ 500.00` activo sin devoluciones | `VoidPayment` ∥ `RegisterRefund C$ 200.00` (ambos actualizan `payments` → serializan) | Rama A: gana la devolución → `refunded_total = 200`; la anulación reintenta → `409 payment_has_refunds`. Rama B: gana la anulación → `is_voided = true`; la devolución reintenta → rechazo (§18.5) | **Nunca** coexisten `is_voided = true` y `refunded_total > 0` (CHECK §18.5); `payments.row_version = +1` del ganador; `orders.row_version = +1` (en rama A el estado queda `Parcial → Parcial`: prueba el touch también en refunds); A1 |
| **T5** | Cancelación concurrente con registro de un pago | Pedido activo `total = C$ 1,000.00`, sin pagos (`SinPago`, saldo 1,000) | `CancelOrder` ∥ `RegisterPayment C$ 400.00` (serializan en `orders.row_version`) | Rama A: gana la cancelación → el pago reintenta → rechazo (pedido cancelado, §5.4 regla 7) → **0** filas de pago. Rama B: gana el pago → persiste (`Parcial`, saldo 600) y luego confirma la cancelación → pedido `Cancelado` **con el pago conservado** (D-03) | Rama A: `orders.row_version = +1`. Rama B: `orders.row_version = +2`; cobros brutos incluyen 400; `por_devolver = 400`; saldos pendientes excluyen el pedido (§18.7). En ambas ramas: sin estados intermedios a medias; A1/A2 |

**Dónde viven:** `Nina.IntegrationTests` (FASE 9; el mecanismo de §19.2 se implementa en FASE 4/5). Son la prueba de aceptación del mecanismo: **T2 y T3 (y la rama A de T4) fallarían si algún handler omitiera el touch**, por lo que también protegen el requisito ante refactorizaciones futuras.

### 19.5 Reglas financieras aprobadas — sin cambios

| Regla / fórmula (§18) | ¿Cambia en 1.3? |
|---|---|
| Fórmulas definitivas de §18.1 (saldo, `cobro_neto`, `payment_status`, invariantes, período) | **No** — intactas |
| Semántica void ≠ refund, bloqueo de anulación con devoluciones (§18.5) | **No** |
| Devoluciones en pedidos no cancelados (§18.6) y D-16*(ii)* | **No** |
| Comportamiento financiero de pedidos cancelados + `por_devolver` (§18.7) | **No** |
| Alineación `row_version` dominio/tablas/EF (§18.8) | **Sí, precisión técnica:** §18.8(3) ahora apunta a la participación explícita (§19.2) |
| Receta transaccional y bumps por command (§18.9) | **Sí, precisión técnica:** paso 4 y bullet del touch (§19.2) |
| `payment_status` (§5.3) | **Sí, precisión solicitada:** nota de **evaluación ordenada** que desambigua `total = 0` (§19.3); mismos estados y transiciones |

**Cambios in situ de la revisión 1.3:** encabezado (nota Revisión 1.3), §5.3 (evaluación ordenada), §18.8(3) y §18.9 (punteros a §19.2), §15 (**D-18**), §16 (estado de FASE 1 → 1.3), §17.11 (**D-18**), resumen ejecutivo, y el agregado de esta §19. No se eliminó ninguna información previa.

### 19.6 Decisiones pendientes tras la revisión 1.3

| ID | Estado tras 1.3 | Detalle |
|---|---|---|
| **D-18 — pedidos gratuitos (`total = 0`)** | ⏳ **Nueva — pendiente del propietario** | Opciones (a)–(d) en §19.3; **recomendación (a)**: permitir con estado `Pagado` (evaluación ordenada ya definida). Necesaria antes de la **FASE 8**. |
| **D-16*(ii)*** — devoluciones en pedidos no cancelados | ⏳ Pendiente (antes de F9) | Sin cambios: propuesta (y) aplicada y recomendada (§18.6). |
| **D-04** — sobrepago | ⏳ Pendiente (antes de F9) | Sin cambios (§18.11): el documento es consistente con cualquier opción. |
| **D-17** — rol anulaciones/devoluciones | ⏳ Pendiente (antes de F9) | Sin cambios: recomendado solo `Admin`. |
| **D-15, D-01, D-02** | ⏳ Bloqueantes de la FASE 2 | Sin cambios (SDK .NET 10, mediador CQRS, UI OpenAPI). |

Ninguna corrección de la revisión 1.3 abre un nuevo bloqueante para la FASE 2.

### 19.7 Restricciones cumplidas

- ✅ **Sin implementación de código** (solo documentación).
- ✅ **Sin instalación de dependencias.**
- ✅ **Sin creación de proyectos.**
- ✅ **Sin iniciar la FASE 2.**
- ✅ **Solo se modificó** `docs/fase-1-auditoria-arquitectura.md`.
- ✅ **Reglas financieras aprobadas intactas** (§19.5): solo precisiones técnicas solicitadas.
- ✅ **Secciones anteriores conservadas** (§1–§18 completos; precisiones señaladas con punteros a §19).
- ✅ **Decisiones de negocio** como pendientes con opciones y recomendación: D-18 (§19.3); siguen D-16*(ii)*, D-04 y D-17.

---

*Fin de la FASE 1 (revisión 1.3). Esperando aprobación de la revisión 1.3; no se inicia la FASE 2 sin instrucción expresa.*
