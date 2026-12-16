# FASE 5.2.2 — Concurrencia optimista y `RowVersion`

> **Repositorio:** `nina-orders-api`
> **Fecha:** 2026-12-15
> **Estado:** FASE 5.2.2 completada y verificada contra PostgreSQL 16 real. **Se detiene aquí; pendiente de autorización explícita para iniciar FASE 5.2.3.**
> **Alcance:** concurrencia optimista de `Order` y `Payment`, traducción de conflictos y verificación de atomicidad `Order` + `Payment` + `Refund`.

---

## 1. Objetivo y alcance

Implementar y verificar el mecanismo de concurrencia optimista sobre `orders.row_version` y `payments.row_version` usando los incrementos que ya realiza el dominio, sin introducir dobles incrementos ni generación automática por PostgreSQL.

Dentro de alcance:

- Traducir `DbUpdateConcurrencyException` a una excepción de Application con código estable (`concurrency.conflict`), sin exponer SQL ni detalles de tablas.
- Verificar con PostgreSQL 16 real:
  - conflicto en `Order`;
  - conflicto en `Payment`;
  - operaciones financieras concurrentes;
  - rollback conjunto de `Order` + `Payment` + `Refund` ante conflicto;
  - incremento exacto de versiones, sin dobles incrementos ni updates artificiales;
  - estabilidad y sincronización determinista en repeticiones.
- Crear pruebas de integración en `tests/Nina.IntegrationTests/Persistence/`.

Fuera de alcance (no se hizo):

- Repositorios concretos, `UnitOfWork`, consultas o reportes.
- Migraciones de producción, seed, JWT, endpoints, middleware HTTP o registro de `NinaDbContext` en `Program.cs`.
- Cambios en `Nina.Domain`, reglas de negocio o configuraciones EF existentes.
- Nuevos paquetes o actualizaciones generales de paquetes.
- Commits o push.

---

## 2. Estado previo verificado

Antes de implementar se confirmó en el código actual:

- `Order.RowVersion` y `Payment.RowVersion` son `int` con setter privado e inician en `0`.
- El dominio ya incrementa la versión exactamente una vez en todas las mutaciones:
  - `Order.ChangeStatus` (también usado por `Cancel`) → `RowVersion++`.
  - `Order.ApplyFinancialUpdate` → `RowVersion++`, aunque `PaymentStatus` no cambie de valor.
  - `Payment.Void` → `RowVersion++`.
  - `Payment.RegisterRefund` → `RowVersion++`.
- Las configuraciones EF ya mapean `RowVersion` como:
  - columna `row_version integer NOT NULL`;
  - `HasDefaultValue(0)`;
  - `ValueGeneratedNever()`;
  - `IsConcurrencyToken()`.
- Los handlers financieros (`RegisterPayment`, `VoidPayment`, `RegisterRefund`) mutan `Order` y `Payment` y realizan una sola llamada a `SaveChangesAsync`.
- No existía una `ConcurrencyException` en Application.
- `NinaDbContext` no traducía `DbUpdateConcurrencyException`.

---

## 3. Implementación

### 3.1 Dominio y mapeo EF sin cambios

No se modificó `Order`, `Payment` ni sus configuraciones EF:

- El dominio ya es la única fuente de incremento de `RowVersion` en cada mutación válida.
- `IsConcurrencyToken()` hace que EF Core use el valor original en el `WHERE` y persista el nuevo valor en el `SET`.
- `ValueGeneratedNever()` evita que PostgreSQL o EF generen otro incremento por su cuenta.

### 3.2 Sin interceptor de `RowVersion` ni `EnsureOrderVersionBump`

No se agregó `SaveChangesInterceptor` de versiones ni un helper `EnsureOrderVersionBump`.

Justificación:

- Todos los caminos de mutación actuales ya incrementan `RowVersion` en el dominio.
- EF Core detecta el cambio de `RowVersion` como propiedad modificada, incluso cuando el único cambio de negocio es el touch financiero (`ApplyFinancialUpdate` con el mismo `PaymentStatus`).
- Un interceptor que incrementara cuando `CurrentValue == OriginalValue` sería redundante hoy y añadiría riesgo de doble incremento o de marcar entidades sin cambios si en el futuro apareciera una modificación fuera del dominio.
- La prueba E verifica que cada mutación incrementa exactamente una vez y que un `SaveChanges` sin cambios persistidos devuelve `0`.

### 3.3 Excepción de Application

En `src/Nina.Application/Common/Exceptions/AppExceptions.cs`:

- `AppException` ahora acepta una `Exception? innerException` opcional para conservar el diagnóstico original.
- Se agregó `ConcurrencyException : AppException` con soporte de `innerException`.
- La taxonomía documenta que el conflicto de concurrencia se traducirá a HTTP 409 en una fase posterior.

### 3.4 Traducción de `DbUpdateConcurrencyException`

En `src/Nina.Infrastructure/Persistence/NinaDbContext.cs` se sobrescribieron:

- `SaveChanges(bool acceptAllChangesOnSuccess)`
- `SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)`

Ambos capturan `DbUpdateConcurrencyException` y lanzan:

- tipo: `ConcurrencyException`;
- código estable: `concurrency.conflict`;
- mensaje en español sin nombres de tablas ni SQL;
- `InnerException`: la `DbUpdateConcurrencyException` original.

No se implementó todavía el mapeo HTTP; la API lo hará posteriormente.

### 3.5 Transacción y atomicidad

No se agregaron transacciones manuales ni `BeginTransaction`.

`DbContext.SaveChanges` / `SaveChangesAsync` ya ejecuta todos los cambios de la llamada en una única transacción. Las pruebas C, D y F confirman que si una parte de la operación financiera falla por concurrencia, no queda persistida ninguna parcialidad: ni el `Payment` insertado, ni el `Refund` insertado, ni el `UPDATE` del `Order` o del `Payment`.

---

## 4. Pruebas de integración contra PostgreSQL 16 real

### 4.1 Infraestructura de prueba

Archivos nuevos en `tests/Nina.IntegrationTests/Persistence/`:

- `PostgresTestDatabase.cs`
  - Lee la variable de entorno `NINA_TEST_POSTGRES` con una conexión de administración a PostgreSQL 16.
  - Crea una base de datos temporal única por ejecución (`nina_concurrency_<guid>`).
  - Crea el esquema con `Database.EnsureCreatedAsync()`; no usa migraciones de producción.
  - Al finalizar limpia pools y elimina la base temporal con `DROP DATABASE ... WITH (FORCE)`.
  - Si la variable no está definida, las pruebas se omiten explícitamente con un motivo; si está definida pero la conexión falla, la prueba falla.
- `PersistenceScenarios.cs`
  - Siembra entidades reales mediante las fábricas del dominio (`User`, `Client`, `Product`, `Order`, `Payment`).
- `ConcurrencyPersistenceTests.cs`
  - Contiene los seis escenarios A–F.

### 4.2 Escenarios implementados

| Escenario | Prueba | Qué verifica |
|---|---|---|
| **A** | `A_order_conflict_rejects_the_stale_update_and_preserves_the_winner` | Dos contextos cargan el mismo `Order` en versión 0. Uno cancela y gana; el otro intenta confirmar con la versión obsoleta. El perdedor recibe `ConcurrencyException` (`concurrency.conflict`) con `DbUpdateConcurrencyException` como `InnerException`. En BD queda solo el estado e historial del ganador y `row_version = 1`. |
| **B** | `B_payment_conflict_rejects_the_stale_void_and_preserves_the_winner` | Dos contextos cargan el mismo `Payment` en versión 0 y ambos intentan anularlo. El ganador persiste `is_voided`, motivo, usuario y `row_version = 1`; el perdedor recibe conflicto y su motivo no queda persistido. |
| **C** | `C_concurrent_refunds_on_the_same_payment_allow_only_one_and_never_over_refund` | Dos contextos cargan el mismo `Order` y `Payment` (pago de 500) y cada uno intenta devolver 300, actualizando también el pedido. Con sincronización determinista, exactamente uno gana y el otro recibe conflicto. En BD queda una única devolución de 300, `refunded_total = 300`, `Payment.RowVersion = 1` y el pedido con la versión/estado del ganador. Nunca se persiste 600. |
| **D** | `D_conflict_on_a_joint_financial_update_rolls_back_order_payment_and_refund_as_one_unit` | Un contexto obsoleto intenta en el mismo `SaveChanges` registrar una devolución (`Refund` + `Payment`) y actualizar el estado financiero del `Order`, mientras otro contexto ya anuló el pago. El guardado falla por conflicto en `Payment`; se verifica que el `Order` conserva su versión y estado previos, `Payment` conserva la anulación ganadora y no queda ningún `Refund` insertado. |
| **E** | `E_every_mutation_increments_row_version_exactly_once_and_unchanged_entities_are_not_updated` | Verifica incrementos exactos: `Order` 0 → 1 (cambio de estado) → 2 (primer pago) → 3 (segundo pago con el mismo `PaymentStatus = Parcial`) → 4 (devolución) → 5 (anulación); `Payment` 0 → 1 en anulación y 0 → 1 en devolución. Comprueba además que un `SaveChangesAsync` sin cambios devuelve `0` (sin updates artificiales). |
| **F** | `F_concurrent_financial_operations_are_stable_across_repetitions` | Repite 4 veces dos registros de pago concurrentes sobre el mismo pedido, sincronizados con barrera. En cada iteración exactamente uno gana y el otro recibe `concurrency.conflict`; queda un solo pago persistido, `Order.RowVersion = 1`, `PaymentStatus = Parcial` y ninguna parcialidad del perdedor. |

### 4.3 Comandos y resultados **[COMPROBADO]**

Entorno de ejecución:

- PostgreSQL local **16.4** (`PostgreSQL 16.4, compiled by Visual C++ build 1940, 64-bit`).
- Variable `NINA_TEST_POSTGRES` definida solo para la ejecución de las pruebas; no se almacenó en el repositorio.

Restore:

```powershell
dotnet restore Nina.sln
```

Resultado: correcto, sin advertencias.

Build:

```powershell
dotnet build Nina.sln -c Release
```

Resultado: **0 errores, 0 advertencias**.

Pruebas de integración con PostgreSQL real:

```powershell
$env:NINA_TEST_POSTGRES = '<conexión de administración a PostgreSQL 16>'
dotnet test tests\Nina.IntegrationTests\Nina.IntegrationTests.csproj -c Release --no-build
```

Resultado:

- Total: **12/12 correctas** (6 smoke previas + 6 nuevas de concurrencia).
- Errores: 0.
- Omitidas: 0.

Suite completa con PostgreSQL real:

```powershell
$env:NINA_TEST_POSTGRES = '<conexión de administración a PostgreSQL 16>'
dotnet test --solution Nina.sln -c Release --no-build
```

Resultado:

- Total: **316/316 correctas**.
- Errores: 0.
- Omitidas: 0.
- Composición: 310 previas + 6 nuevas de integración de concurrencia.

Comportamiento sin variable de entorno:

```powershell
dotnet test tests\Nina.IntegrationTests\Nina.IntegrationTests.csproj -c Release --no-build
```

Resultado: 6 smoke correctas y 6 de concurrencia omitidas con el mensaje explícito de que falta `NINA_TEST_POSTGRES`. CI no requiere PostgreSQL para seguir pasando, pero las pruebas de concurrencia solo se ejecutan cuando la variable está configurada.

---

## 5. Archivos modificados y creados

Modificados:

- `src/Nina.Application/Common/Exceptions/AppExceptions.cs`
- `src/Nina.Infrastructure/Persistence/NinaDbContext.cs`

Creados:

- `tests/Nina.IntegrationTests/Persistence/PostgresTestDatabase.cs`
- `tests/Nina.IntegrationTests/Persistence/PersistenceScenarios.cs`
- `tests/Nina.IntegrationTests/Persistence/ConcurrencyPersistenceTests.cs`
- `docs/fase-5.2.2-concurrencia-optimista.md`

No se modificaron en esta fase:

- `src/Nina.Domain/**`
- `src/Nina.Infrastructure/Persistence/Configurations/**`
- `src/Nina.Infrastructure/Persistence/Converters/**`
- `src/Nina.Api/**`
- `Program.cs`
- `Directory.Packages.props`, `*.csproj`
- Migraciones, repositorios, `UnitOfWork`, consultas, seed o CI.

---

## 6. Hechos comprobados

- El dominio actual ya cubre todos los incrementos de `RowVersion`; no se añadió interceptor ni doble incremento.
- EF Core usa `RowVersion` original para detectar conflictos y persiste el nuevo valor, verificado en PostgreSQL 16 real.
- `DbUpdateConcurrencyException` se traduce a `ConcurrencyException` con código estable `concurrency.conflict`.
- Las operaciones financieras concurrentes tienen un único ganador; el perdedor no deja pagos, devoluciones ni actualizaciones parciales.
- El rollback conjunto `Order` + `Payment` + `Refund` ocurre dentro de la transacción de `SaveChanges`.
- Las versiones incrementan exactamente una vez por mutación válida y no hay updates artificiales en entidades sin cambios.
- Build Release sin advertencias y suite completa **316/316** con PostgreSQL 16 real.

## 7. Próximo paso

FASE 5.2.2 finalizada. **No se inicia FASE 5.2.3** (repositorios y Unit of Work) hasta recibir autorización explícita.
