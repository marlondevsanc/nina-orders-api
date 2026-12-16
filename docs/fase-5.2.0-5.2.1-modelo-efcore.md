# FASE 5.2.0 - 5.2.1 - Dependencias EF Core/Npgsql y modelo base de persistencia PostgreSQL 16

## 1. Alcance ejecutado

Se implementaron exclusivamente:

- **FASE 5.2.0:** incorporación de EF Core, Npgsql y EF Core Design en `Nina.Infrastructure`, manteniendo CPM.
- **FASE 5.2.1:** `NinaDbContext`, convertidores de value objects y configuraciones Fluent API de las 8 entidades de dominio.
- Pruebas nuevas de modelo y actualización de pruebas de arquitectura.
- Este informe.

No se modificaron entidades ni contratos de `Nina.Domain` / `Nina.Application`. No se implementaron repositorios, `UnitOfWork`, consultas, interceptores, migraciones, seed JWT, endpoints ni wiring en `Program.cs`.

## 2. Dependencias (FASE 5.2.0)

### 2.1 Paquetes directos en `Nina.Infrastructure`

Agregados en `src/Nina.Infrastructure/Nina.Infrastructure.csproj`:

- `Microsoft.EntityFrameworkCore` `10.0.16`
- `Microsoft.EntityFrameworkCore.Design` `10.0.16`
  - Justificación: preparación de migraciones de las fases posteriores.
  - `PrivateAssets=all`, con assets `runtime; build; native; contentfiles; analyzers; buildtransitive`.
- `Npgsql.EntityFrameworkCore.PostgreSQL` `10.0.4`

### 2.2 Gestión central de versiones

`Directory.Packages.props` mantiene:

- `ManagePackageVersionsCentrally=true`
- `CentralPackageTransitivePinningEnabled=true`
- Versiones centrales de los tres paquetes anteriores.
- Pin transitivo de `Microsoft.EntityFrameworkCore.Relational` `10.0.16` (sin `PackageReference` directo).

**Motivo del pin transitivo:** Npgsql acepta `Relational` desde `10.0.15`, mientras `Design` `10.0.16` arrastraba `Relational` `10.0.16`. Sin el pin, MSBuild reportaba `MSB3277` (conflicto entre `10.0.15` y `10.0.16`) en `Nina.Api` y `Nina.IntegrationTests`. Con el pin el restore y el build quedan sin advertencias.

### 2.3 Límites arquitectónicos

- `Nina.Domain` sigue sin referencias a paquetes EF Core/Npgsql.
- `Nina.Application` no incorpora paquetes EF Core/Npgsql.
- `Nina.Api` no incorpora paquetes EF Core/Npgsql.
- EF Core/Npgsql/Design solo están referenciados directamente por `Nina.Infrastructure`.

### 2.4 Verificación de restore y compilación **[COMPROBADO]**

Comandos ejecutados:

```powershell
dotnet restore Nina.sln --force
dotnet build Nina.sln -c Release --no-restore
```

Resultado:

- Restore: `EXIT=0`, sin advertencias.
- Indicadores: `NU1903=0`, `NU1904=0`, `NU1605=0`.
- Build Release: `0 errores`, `0 advertencias`.

## 3. Modelo base de persistencia (FASE 5.2.1)

### 3.1 Archivos creados

- `src/Nina.Infrastructure/Persistence/NinaDbContext.cs`
- `src/Nina.Infrastructure/Persistence/Converters/MoneyConverter.cs`
- `src/Nina.Infrastructure/Persistence/Converters/OrderNumberConverter.cs`
- `src/Nina.Infrastructure/Persistence/Configurations/ClientConfiguration.cs`
- `src/Nina.Infrastructure/Persistence/Configurations/ProductConfiguration.cs`
- `src/Nina.Infrastructure/Persistence/Configurations/OrderConfiguration.cs`
- `src/Nina.Infrastructure/Persistence/Configurations/OrderLineConfiguration.cs`
- `src/Nina.Infrastructure/Persistence/Configurations/OrderStatusHistoryEntryConfiguration.cs`
- `src/Nina.Infrastructure/Persistence/Configurations/PaymentConfiguration.cs`
- `src/Nina.Infrastructure/Persistence/Configurations/RefundConfiguration.cs`
- `src/Nina.Infrastructure/Persistence/Configurations/UserConfiguration.cs`

### 3.2 `NinaDbContext`

- Expone 8 `DbSet`: `Clients`, `Products`, `Orders`, `OrderLines`, `OrderStatusHistory`, `Payments`, `Refunds`, `Users`.
- Registra conversiones globales mediante `ConfigureConventions`:
  - `Money` ↔ `decimal` con `MoneyConverter`.
  - `OrderNumber` ↔ `string` con `OrderNumberConverter`.
- Aplica configuraciones con `ApplyConfigurationsFromAssembly(typeof(NinaDbContext).Assembly)`.
- No incluye `OnConfiguring`, cadena de conexión, `Database.Migrate()` ni registro en DI.

### 3.3 Tablas y columnas

Se mapearon las 8 entidades a tablas snake_case con columnas snake_case, claves primarias `pk_*` y `uuid`:

| Entidad | Tabla | Columnas principales |
|---|---|---|
| `Client` | `clients` | `id, name, phone, address, notes, is_active` |
| `Product` | `products` | `id, name, description, unit_price, is_active` |
| `Order` | `orders` | `id, order_number, client_id, client_name_snapshot, client_phone_snapshot, delivery_address_snapshot, registered_at, scheduled_delivery_at, status, payment_status, total, created_by, row_version` |
| `OrderLine` | `order_lines` | `id, order_id, product_id, product_name, unit_price, quantity, subtotal` |
| `OrderStatusHistoryEntry` | `order_status_history` | `id, order_id, from_status, to_status, changed_at, changed_by, reason` |
| `Payment` | `payments` | `id, order_id, amount, payment_method, paid_at, is_voided, reference, void_reason, voided_at, voided_by, refunded_total, created_by, row_version` |
| `Refund` | `refunds` | `id, payment_id, amount, refunded_at, reason, created_by` |
| `User` | `users` | `id, name, username, password_hash, role, is_active` |

Precisiones comprobadas por el modelo:

- Todos los importes `Money` usan `numeric(18,2)`.
- `Order.OrderNumber` usa `OrderNumberConverter` y `HasMaxLength(15)`; Npgsql lo mapea a `character varying(15)`. El formato real `ORD-AAAA-NNNNNN` tiene 15 caracteres.
- Todas las fechas (`DateTimeOffset` / `DateTimeOffset?`) usan `timestamptz`, sin conversión personalizada a hora local.
- Todos los `Guid` / `Guid?` usan `uuid` y `ValueGeneratedNever()`.
- `OrderLine.ProductId` y `Payment.VoidedBy` son opcionales.

### 3.4 Enums

Persistidos como `text` mediante conversión a string, con CHECKs usando los nombres exactos del dominio:

- `OrderStatus`: `Pendiente`, `Confirmado`, `EnPreparacion`, `EnReparto`, `Entregado`, `Cancelado`.
- `PaymentStatus`: `SinPago`, `Parcial`, `Pagado`, `Excedente`.
- `PaymentMethod`: `Efectivo`, `Transferencia`, `Tarjeta`.
- `UserRole`: `Admin`, `Operator`.

### 3.5 Relaciones, navegaciones y borrado

- 11 FKs escalares con `DeleteBehavior.Restrict`:
  - `fk_orders_client`, `fk_orders_created_by`
  - `fk_order_lines_order`, `fk_order_lines_product`
  - `fk_order_status_history_order`, `fk_order_status_history_changed_by`
  - `fk_payments_order`, `fk_payments_created_by`, `fk_payments_voided_by`
  - `fk_refunds_payment`, `fk_refunds_created_by`
- Sin navegaciones de referencia innecesarias.
- Colecciones configuradas con backing fields privados y `PropertyAccessMode.Field`:
  - `Order.Lines` → `_lines`
  - `Order.StatusHistory` → `_statusHistory`
  - `Payment.Refunds` → `_refunds`

### 3.6 Índices y restricciones CHECK

- Índices únicos:
  - `UX_orders_order_number` sobre `order_number`.
  - `UX_users_username` sobre `username`.
- Índice descendente `IX_orders_registered_at` sobre `registered_at`.
- Resto de índices según la auditoría de persistencia (23 índices en total; nombres y columnas verificados en pruebas).
- CHECKs exactos por tabla, entre ellos:
  - `CK_orders_order_number_format` con regex `^ORD-[0-9]{4}-[0-9]{6}$`.
  - `CK_orders_status`, `CK_orders_payment_status`, `CK_orders_total_non_negative`.
  - `CK_order_lines_quantity_positive`, `CK_order_lines_unit_price_non_negative`, `CK_order_lines_subtotal_non_negative`.
  - `CK_products_unit_price_non_negative`.
  - CHECKs de estados del historial.
  - `CK_payments_amount_positive`, `CK_payments_method`, `CK_payments_refunded_total_non_negative`, `CK_payments_refunded_total_not_exceed_amount`, `CK_payments_void_without_refunds`, `CK_payments_void_traceability`.
  - `CK_refunds_amount_positive`.
  - `CK_users_role`.
- **D-04:** no se creó ningún CHECK que prohíba pagos por encima del total/saldo del pedido.

### 3.7 `RowVersion`

En `Order` y `Payment`:

- Columna `row_version integer NOT NULL`.
- `HasDefaultValue(0)`.
- `ValueGeneratedNever()`.
- `IsConcurrencyToken()`.

**No se agregó** generación automática de incremento, interceptor de concurrencia ni prueba contra PostgreSQL real. El incremento de `RowVersion` en operaciones de dominio y la estrategia de concurrencia EF quedan pendientes para fases posteriores.

## 4. Pruebas implementadas

### 4.1 Proyecto nuevo `tests/Nina.InfrastructureTests`

Agregado a `Nina.sln` dentro de `tests/`, con:

- `xunit.v3`
- `Shouldly`
- Referencias a `Nina.Domain` y `Nina.Infrastructure`

Archivos:

- `tests/Nina.InfrastructureTests/Nina.InfrastructureTests.csproj`
- `tests/Nina.InfrastructureTests/Persistence/PersistenceTestModel.cs`
- `tests/Nina.InfrastructureTests/Persistence/ConverterTests.cs`
- `tests/Nina.InfrastructureTests/Persistence/NinaDbContextModelTests.cs`

Cobertura (18 pruebas):

- Construcción del modelo sin abrir conexión a PostgreSQL.
- 8 `DbSet` y 8 tablas esperadas.
- Claves primarias `pk_*` y `ValueGeneratedNever()` para UUIDs.
- Nombres de columnas, tipos de almacenamiento, nulabilidad y longitudes máximas.
- Convertidores `MoneyConverter` y `OrderNumberConverter` (incluido redondeo y rechazo de valores inválidos).
- `Money` ↔ `numeric(18,2)` y `OrderNumber` ↔ `character varying(15)`.
- Enums en `text` con nombres exactos y CHECKs correspondientes.
- Fechas `timestamptz` sin conversiones personalizadas.
- Nombres y SQL de todos los CHECKs, incluida la ausencia de restricciones de sobrepago.
- 11 FKs escalares con `DeleteBehavior.Restrict` y cardinalidades esperadas.
- 23 índices con unicidad, columnas y orden descendente esperados.
- `RowVersion` como token de concurrencia no generado y con default `0`.
- Backing fields privados y `PropertyAccessMode.Field`.

Las pruebas de metadatos usan el modelo de diseño de EF Core (`IDesignTimeModel`) para inspeccionar CHECKs, índices y conversiones; no abren conexión ni ejecutan SQL contra PostgreSQL.

### 4.2 Pruebas de arquitectura actualizadas

`tests/Nina.ArchitectureTests/ProjectStructureTests.cs` ahora verifica además:

- `Nina.Infrastructure` referencia exactamente EF Core, EF Core Design y Npgsql; `Design` tiene `PrivateAssets=all`.
- Ningún proyecto de producción fuera de `Nina.Infrastructure` referencia EF Core/Npgsql.
- `Nina.InfrastructureTests` referencia `Nina.Domain` e `Nina.Infrastructure` y usa solo `Shouldly` y `xunit.v3`.
- Todos los proyectos, incluido el nuevo, apuntan a `net10.0`.

### 4.3 Ejecución completa **[COMPROBADO]**

Comando:

```powershell
dotnet test --solution Nina.sln -c Release --no-build
```

Resultado:

- Total: **310/310 correctas**
- Errores: 0
- Omitidas: 0
- Composición: 289 pruebas previas + 18 nuevas de infraestructura + 3 nuevas de arquitectura.

## 5. Hechos comprobados y pendientes

### Comprobado

- Compilación Release completa sin errores ni advertencias.
- Restore sin advertencias y sin `NU1903`, `NU1904` ni `NU1605`.
- Modelo EF Core construido correctamente con el proveedor Npgsql.
- Metadatos de tablas, columnas, conversiones, CHECKs, FKs, índices, backing fields y `RowVersion` verificados por pruebas.
- Suite completa en verde.

### Pendiente / no validado en esta fase

- **No se validó contra una instancia real de PostgreSQL 16.** Las pruebas son de modelo y no abren conexión; no se ejecutaron migraciones ni `Database.Migrate()`.
- **No está implementada ni probada la concurrencia optimista real**: no hay interceptor que incremente `row_version` en base de datos ni prueba de conflictos.
- No hay repositorios, `UnitOfWork`, consultas, migraciones, seed JWT/usuarios, endpoints ni registro de `NinaDbContext` en `Program.cs`.
- No se hicieron commits ni push.

## 6. Próximo paso

Continuar con **FASE 5.2.2** según el plan acordado (repositorios, `UnitOfWork`, consultas y demás componentes de infraestructura), sin asumir que la concurrencia o las migraciones reales ya están resueltas.
