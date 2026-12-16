# FASE 5.2.3 — Repositorios EF, `UnitOfWork` y numeración anual

> **Repositorio:** `nina-orders-api`
> **Fecha:** 2026-12-15
> **Estado:** FASE 5.2.3 completada y verificada contra PostgreSQL 16 real. **Se detiene aquí; pendiente de autorización explícita para iniciar FASE 5.2.4.**
> **Alcance:** repositorios EF concretos, `UnitOfWork`, `ICurrentUser`, `IDateTime`/calendario de negocio, numeración anual de pedidos y registro de persistencia.

---

## 1. Objetivo y alcance

Implementar la capa de persistencia concreta de Infrastructure sobre el modelo EF Core existente, sin modificar el dominio ni los contratos de Application.

Dentro de alcance:

- `BusinessTimeZone` con la zona de negocio `America/Managua`.
- `SystemClock` y `CurrentUser` como adaptadores de `IDateTime` e `ICurrentUser`.
- Repositorios concretos de `Client`, `Product`, `Order`, `Payment` y `User`.
- `UnitOfWork` como única puerta de `SaveChangesAsync` y transacción implícita.
- Numeración anual segura de pedidos mediante secuencias PostgreSQL.
- `AddInfrastructure(connectionString)` con los registros de DI.
- Decisión documentada sobre el seed de Admin.
- Pruebas unitarias, de infraestructura y de integración con PostgreSQL 16 real.

Fuera de alcance (no se hizo):

- Migraciones de producción, seed, JWT, endpoints, middleware HTTP o modificación de `Program.cs`.
- Cambios en `Nina.Domain`, reglas de negocio o contratos de Application.
- Nuevos paquetes o referencias entre proyectos.
- Commits o push.

---

## 2. Implementación

### 2.1 Calendario de negocio y reloj

En `src/Nina.Application/Common/Time/BusinessTimeZone.cs`:

- Zona de negocio `America/Managua` (`America/Managua` con fallback seguro a la zona local si no estuviera disponible en el runtime).
- `ToLocal(DateTimeOffset)` convierte el instante UTC a hora local de negocio.
- `GetYear(DateTimeOffset)` devuelve el año calendario visible en Managua.
- `GetDate(DateTimeOffset)` devuelve la fecha local de negocio.

`CreateOrderHandler` captura `now = clock.UtcNow` una sola vez por solicitud y usa `BusinessTimeZone.GetYear(now)` para calcular el número de pedido; el pedido y su número se guardan en la misma llamada a `SaveChangesAsync`.

En Infrastructure:

- `SystemClock` implementa `IDateTime` devolviendo `DateTimeOffset.UtcNow`.
- `CurrentUser` implementa `ICurrentUser`; su estado por defecto es anónimo (`Guid.Empty`, `IsAuthenticated = false`, `Role = null`). `SignIn` valida un `UserId` no vacío y un rol definido; `SignOut` restablece el anonimato.
- `AddInfrastructure` registra `CurrentUser` y `ICurrentUser` como `Scoped` apuntando a la **misma instancia** por scope.

### 2.2 Repositorios y `UnitOfWork`

Archivos nuevos en `src/Nina.Infrastructure/Persistence/`:

- `UnitOfWork.cs`: implementa `IUnitOfWork`; su método de guardado llama a `NinaDbContext.SaveChangesAsync` y propaga `ConcurrencyException` ya traducida por el contexto.
- `Repositories/ClientRepository.cs`
  - Listado con búsqueda, filtro `IsActive`, orden y paginación; `AsNoTracking`.
  - `GetByIdAsync` con tracking.
- `Repositories/ProductRepository.cs`
  - Listado con búsqueda, filtro `IsActive`, orden y paginación; `AsNoTracking`.
  - `GetByIdAsync` y `GetByIdsAsync` con tracking.
- `Repositories/OrderRepository.cs`
  - `GetByIdAsync` y `GetByNumberAsync` cargan `Lines` y `StatusHistory` con tracking.
  - Listado `AsNoTracking` con filtros de estado, pago, cliente, rango de fechas, orden, paginación; incluye `Lines` y no carga el historial.
  - Búsqueda de texto con `EF.Functions.ILike` sobre el número de pedido y el nombre del cliente.
- `Repositories/PaymentRepository.cs`
  - Carga de `Payment` con `Refunds` y ordenación por fecha de devolución.
  - Listado por pedido con `Refunds` y tracking.
- `Repositories/UserRepository.cs`
  - Búsqueda exacta por nombre de usuario y por id.
- `Repositories/LikePattern.cs`
  - Centraliza la construcción del patrón de búsqueda.
  - Escapa `\`, `%` y `_` para que el texto del usuario se interprete como literal, y envuelve el término en `%...%`.

Ningún repositorio llama a `SaveChangesAsync`; toda persistencia pasa por `IUnitOfWork`.

### 2.3 Numeración anual de pedidos

`OrderRepository.GetNextOrderNumberSequenceAsync`:

- Obtiene el año con `BusinessTimeZone.GetYear(clock.UtcNow)`.
- Valida que el año esté entre `1000` y `9999`.
- Usa una secuencia PostgreSQL por año: `orders_order_number_seq_{year}`.
- Comprueba la existencia con `to_regclass(...)`, crea la secuencia perezosamente con `CREATE SEQUENCE IF NOT EXISTS` y consume el siguiente valor con `nextval`.
- Serializa la creación de secuencias con `pg_advisory_lock(5_202_301)` y libera el lock en `finally`.
- Abre y cierra la conexión solo si era necesario; respeta una transacción ambiente (`CurrentTransaction`).
- La secuencia de cada año comienza en 1 y es independiente de los demás años.

La estrategia permite que el año de negocio de Managua determine la secuencia sin agregar entidades al modelo EF ni romper la prueba que exige exactamente 8 entity types.

### 2.4 Registro de DI

En `src/Nina.Infrastructure/ServiceCollectionExtensions.cs`:

```csharp
public static IServiceCollection AddInfrastructure(
    this IServiceCollection services,
    string connectionString)
```

Registros:

- `NinaDbContext` con `UseNpgsql(connectionString)`: `Scoped`.
- `IClientRepository` → `ClientRepository`, `IProductRepository` → `ProductRepository`, `IOrderRepository` → `OrderRepository`, `IPaymentRepository` → `PaymentRepository`, `IUserRepository` → `UserRepository`: `Scoped`.
- `IUnitOfWork` → `UnitOfWork`: `Scoped`.
- `IDateTime` → `SystemClock`: `Singleton`.
- `CurrentUser` y `ICurrentUser`: `Scoped`, compartiendo la misma instancia.
- Rechaza `connectionString` nula, vacía o solo con espacios con `ArgumentException`.

### 2.5 Decisión sobre seed de Admin

El seed del usuario Admin **se difiere justificadamente a FASE 6** y queda documentado en el XML de `AddInfrastructure`.

Motivos:

- `IPasswordHasher` solo expone `Verify`; no existe ningún método para generar un hash desde Infrastructure ni desde Application.
- No se agregó al contrato un método de hash, no se implementó el hasher en esta fase y no se realizaron hashes propios ni valores por defecto.
- Insertar un Admin con una contraseña precalculada o un hash manual habría acoplado Infrastructure a supuestos de seguridad ajenos a los contratos actuales.
- La fase 6 incorporará el hasher y el seed de forma conjunta y verificable.

---

## 3. Pruebas

### 3.1 Archivos de prueba agregados

Integración (PostgreSQL 16 real):

- `tests/Nina.IntegrationTests/Persistence/RepositoryPersistenceTests.cs`
  - 8 escenarios nuevos:
    - `AddAsync` no guarda por sí solo; `UnitOfWork` persiste el conjunto.
    - Carga de `Order` por id/número con `Lines` y `StatusHistory`, tracking, `AsNoTracking` en listado y actualización con `UnitOfWork`.
    - Listado de `Order` con filtros de estado, pago, cliente, rango de fechas, búsqueda, orden, paginación y conteo.
    - `Client`/`Product`: filtros, orden, búsqueda, paginación, `GetById`/`GetByIds` y tracking.
    - `Payment`: carga de `Refunds` y listado por pedido.
    - `User`: búsqueda por id/nombre.
    - Concurrencia por secuencia anual: pedidos concurrentes en el mismo año y reinicio en un año distinto.
    - `CreateOrderHandler` end-to-end con frontera de año en hora de Managua.

Unitaria / Infraestructura:

- `tests/Nina.InfrastructureTests/Auth/CurrentUserTests.cs`
- `tests/Nina.InfrastructureTests/DependencyInjection/ServiceCollectionExtensionsTests.cs`
- `tests/Nina.InfrastructureTests/Time/SystemClockTests.cs`
- `tests/Nina.UnitTests/Application/BusinessTimeZoneTests.cs`

Correcciones realizadas durante la verificación:

- La búsqueda de `Client` y `Product` usa `EF.Functions.ILike(...)` con carácter de escape explícito `"\\"`, para que `%`, `_` y `\` del término se traten como literales.
- La secuencia comprueba existencia con `to_regclass` antes de crear, evitando que un `nextval` fallido deje una transacción PostgreSQL abortada.
- La aserción de DI acepta registros por factory y verifica que `ICurrentUser` y `CurrentUser` resuelvan la misma instancia anónima.
- Las pruebas usan `TestContext.Current.CancellationToken` para evitar advertencias de xUnit.

### 3.2 Comandos y resultados **[COMPROBADO]**

Entorno:

- PostgreSQL local **16.4** en `127.0.0.1:5432`.
- Variable `NINA_TEST_POSTGRES` definida solo en la sesión de ejecución; no se almacenó en el repositorio.

Build:

```powershell
dotnet build Nina.sln -c Release --no-restore
```

Resultado: **0 errores, 0 advertencias**.

Suite completa:

```powershell
$env:NINA_TEST_POSTGRES = '<conexión de administración a PostgreSQL 16>'
dotnet test Nina.sln -c Release --no-build
```

Resultado:

- Total: **334/334 correctas**.
- Errores: 0.
- Omitidas: 0.
- Composición: 316 pruebas previas + 18 nuevas (8 de integración, 10 unitarias/infraestructura).

Las pruebas de integración usan bases de datos temporales por ejecución, creadas y eliminadas por `PostgresTestDatabase`; no requieren migraciones de producción.

---

## 4. Archivos modificados y creados

Modificados:

- `src/Nina.Application/Orders/Handlers/CreateOrderHandler.cs`

Creados en `src/Nina.Application`:

- `src/Nina.Application/Common/Time/BusinessTimeZone.cs`

Creados en `src/Nina.Infrastructure`:

- `src/Nina.Infrastructure/ServiceCollectionExtensions.cs`
- `src/Nina.Infrastructure/Auth/CurrentUser.cs`
- `src/Nina.Infrastructure/Time/SystemClock.cs`
- `src/Nina.Infrastructure/Persistence/UnitOfWork.cs`
- `src/Nina.Infrastructure/Persistence/Repositories/ClientRepository.cs`
- `src/Nina.Infrastructure/Persistence/Repositories/ProductRepository.cs`
- `src/Nina.Infrastructure/Persistence/Repositories/OrderRepository.cs`
- `src/Nina.Infrastructure/Persistence/Repositories/PaymentRepository.cs`
- `src/Nina.Infrastructure/Persistence/Repositories/UserRepository.cs`
- `src/Nina.Infrastructure/Persistence/Repositories/LikePattern.cs`

Creados en pruebas:

- `tests/Nina.IntegrationTests/Persistence/RepositoryPersistenceTests.cs`
- `tests/Nina.InfrastructureTests/Auth/CurrentUserTests.cs`
- `tests/Nina.InfrastructureTests/DependencyInjection/ServiceCollectionExtensionsTests.cs`
- `tests/Nina.InfrastructureTests/Time/SystemClockTests.cs`
- `tests/Nina.UnitTests/Application/BusinessTimeZoneTests.cs`

Creado en documentación:

- `docs/fase-5.2.3-repositorios-unitofwork.md`

No se modificaron en esta fase:

- `src/Nina.Api/**`, `Program.cs`
- `src/Nina.Domain/**`
- `src/Nina.Infrastructure/Persistence/NinaDbContext.cs`
- configuraciones EF, convertidores, migraciones
- referencias entre proyectos o paquetes
- `Directory.Packages.props`, `*.csproj`

---

## 5. Hechos comprobados

- Los repositorios concretos satisfacen las interfaces de Application y no guardan cambios por sí mismos.
- `UnitOfWork` persiste de forma atómica el conjunto de cambios mediante la transacción de `SaveChangesAsync`.
- Los listados de `Client`, `Product` y `Order` son `AsNoTracking`; las cargas por id y las operaciones de escritura usan tracking.
- `Client`/`Product` buscan literalmente `%`, `_` y `\` sin que el escape rompa la consulta.
- La numeración anual usa PostgreSQL real, es segura ante concurrencia y se reinicia por año según el calendario de `America/Managua`.
- El seed de Admin queda justificadamente diferido por la ausencia de `IPasswordHasher.Hash` y documentado en `AddInfrastructure`.
- Build Release sin advertencias y suite completa **334/334** con PostgreSQL 16 real.

## 6. Próximo paso

FASE 5.2.3 finalizada. **No se inicia FASE 5.2.4** hasta recibir autorización explícita.
