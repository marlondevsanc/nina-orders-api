using Nina.Application.Abstractions;
using Nina.Application.Auth;
using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Paging;
using Nina.Domain.Clients;
using Nina.Domain.Orders;
using Nina.Domain.Payments;
using Nina.Domain.Products;
using Nina.Domain.Users;

namespace Nina.UnitTests.Application.Fakes;

/// <summary>Reloj controlable: los handlers nunca leen la hora del sistema.</summary>
internal sealed class FakeClock(DateTimeOffset utcNow) : IDateTime
{
    public DateTimeOffset UtcNow { get; set; } = utcNow;
}

/// <summary>
/// Usuario de la solicitud (sustituye al token en FASE 6). Por defecto: autenticado con
/// rol <c>Admin</c>, que es el perfil que D-17 exige en anulaciones/devoluciones; las
/// pruebas de autorización construyen instancias distintas.
/// </summary>
internal sealed class FakeCurrentUser(Guid userId) : ICurrentUser
{
    public Guid UserId { get; set; } = userId;

    public bool IsAuthenticated { get; set; } = true;

    public UserRole? Role { get; set; } = UserRole.Admin;
}

/// <summary>
/// Cuenta las invocaciones de <c>IUnitOfWork.SaveChangesAsync()</c> (y nada más) para
/// verificar el límite de UNA llamada por caso de uso (FASE 1 §5.7/§8.2). El contador es
/// <b>acumulado por prueba</b>: varios casos de uso en la misma prueba suman (p. ej.
/// registrar pago + anular = 2). Las aserciones que verifican un caso de uso concreto
/// llaman a <see cref="Reset"/> antes de operar y esperan exactamente 1 (o 0 si la
/// operación se rechaza).
/// </summary>
internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public int SaveCount { get; private set; }

    /// <summary>Pone el contador a cero antes de ejecutar el caso de uso bajo prueba.</summary>
    public void Reset() => SaveCount = 0;

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveCount++;
        return Task.CompletedTask;
    }
}

/// <summary>Hash de prueba determinista (la implementación real es PBKDF2, FASE 6).</summary>
internal sealed class FakePasswordHasher : IPasswordHasher
{
    public string Hash(string password) => $"pbkdf2:{password}";

    public bool Verify(string password, string passwordHash) => passwordHash == Hash(password);
}

internal sealed class InMemoryClientRepository : IClientRepository
{
    private readonly List<Client> _items = [];

    public IReadOnlyList<Client> Items => _items;

    public Task<Client?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_items.FirstOrDefault(client => client.Id == id));

    public Task AddAsync(Client client, CancellationToken cancellationToken = default)
    {
        _items.Add(client);
        return Task.CompletedTask;
    }

    public Task<PagedResult<Client>> ListAsync(ClientListFilter filter, CancellationToken cancellationToken = default)
    {
        IEnumerable<Client> query = _items;

        if (filter.IsActive.HasValue)
        {
            query = query.Where(client => client.IsActive == filter.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(client =>
                client.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                client.Phone.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        query = filter.Sort?.ToLowerInvariant() switch
        {
            "phone" => filter.Descending
                ? query.OrderByDescending(client => client.Phone)
                : query.OrderBy(client => client.Phone),
            _ => filter.Descending
                ? query.OrderByDescending(client => client.Name)
                : query.OrderBy(client => client.Name),
        };

        return Task.FromResult(Page(query.ToList(), filter.Page, filter.PageSize));
    }

    private static PagedResult<Client> Page(IReadOnlyList<Client> items, int page, int pageSize)
    {
        var pageItems = items.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new PagedResult<Client>(pageItems, page, pageSize, items.Count);
    }
}

internal sealed class InMemoryProductRepository : IProductRepository
{
    private readonly List<Product> _items = [];

    public IReadOnlyList<Product> Items => _items;

    public Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_items.FirstOrDefault(product => product.Id == id));

    public Task<IReadOnlyDictionary<Guid, Product>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, Product>>(
            _items.Where(product => ids.Contains(product.Id)).ToDictionary(product => product.Id));

    public Task AddAsync(Product product, CancellationToken cancellationToken = default)
    {
        _items.Add(product);
        return Task.CompletedTask;
    }

    public Task<PagedResult<Product>> ListAsync(ProductListFilter filter, CancellationToken cancellationToken = default)
    {
        IEnumerable<Product> query = _items;

        if (filter.IsActive.HasValue)
        {
            query = query.Where(product => product.IsActive == filter.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(product => product.Name.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        query = filter.Sort?.ToLowerInvariant() switch
        {
            "unitprice" => filter.Descending
                ? query.OrderByDescending(product => product.UnitPrice.Amount)
                : query.OrderBy(product => product.UnitPrice.Amount),
            _ => filter.Descending
                ? query.OrderByDescending(product => product.Name)
                : query.OrderBy(product => product.Name),
        };

        var items = query.ToList();
        var pageItems = items.Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToList();
        return Task.FromResult(new PagedResult<Product>(pageItems, filter.Page, filter.PageSize, items.Count));
    }
}

internal sealed class InMemoryOrderRepository : IOrderRepository
{
    private readonly List<Order> _items = [];
    private long _sequence;

    public IReadOnlyList<Order> Items => _items;

    public Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_items.FirstOrDefault(order => order.Id == id));

    public Task<Order?> GetByNumberAsync(string orderNumber, CancellationToken cancellationToken = default) =>
        Task.FromResult(_items.FirstOrDefault(order => order.OrderNumber.Value == orderNumber));

    public Task AddAsync(Order order, CancellationToken cancellationToken = default)
    {
        _items.Add(order);
        return Task.CompletedTask;
    }

    public Task<long> GetNextOrderNumberSequenceAsync(CancellationToken cancellationToken = default)
    {
        _sequence++;
        return Task.FromResult(_sequence);
    }

    public Task<PagedResult<Order>> ListAsync(OrderListFilter filter, CancellationToken cancellationToken = default)
    {
        IEnumerable<Order> query = _items;

        if (filter.Status.HasValue)
        {
            query = query.Where(order => order.Status == filter.Status.Value);
        }

        if (filter.PaymentStatus.HasValue)
        {
            query = query.Where(order => order.PaymentStatus == filter.PaymentStatus.Value);
        }

        if (filter.ClientId.HasValue)
        {
            query = query.Where(order => order.ClientId == filter.ClientId.Value);
        }

        if (filter.From.HasValue)
        {
            query = query.Where(order => order.RegisteredAt >= filter.From.Value);
        }

        if (filter.To.HasValue)
        {
            query = query.Where(order => order.RegisteredAt < filter.To.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(order =>
                order.OrderNumber.Value.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                order.ClientNameSnapshot.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        query = filter.Sort?.ToLowerInvariant() switch
        {
            "ordernumber" => filter.Descending
                ? query.OrderByDescending(order => order.OrderNumber.Value)
                : query.OrderBy(order => order.OrderNumber.Value),
            "total" => filter.Descending
                ? query.OrderByDescending(order => order.Total.Amount)
                : query.OrderBy(order => order.Total.Amount),
            _ => filter.Descending
                ? query.OrderByDescending(order => order.RegisteredAt)
                : query.OrderBy(order => order.RegisteredAt),
        };

        var items = query.ToList();
        var pageItems = items.Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToList();
        return Task.FromResult(new PagedResult<Order>(pageItems, filter.Page, filter.PageSize, items.Count));
    }
}

/// <summary>
/// Los pagos se devuelven siempre como las MISMAS instancias (mapa de identidad de EF)
/// para que los handlers calculen los totales sobre el agregado mutado.
/// </summary>
internal sealed class InMemoryPaymentRepository : IPaymentRepository
{
    private readonly List<Payment> _items = [];

    public IReadOnlyList<Payment> Items => _items;

    public Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_items.FirstOrDefault(payment => payment.Id == id));

    public Task AddAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        _items.Add(payment);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Payment>> ListByOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Payment>>(_items.Where(payment => payment.OrderId == orderId).ToList());
}

internal sealed class InMemoryUserRepository : IUserRepository
{
    private readonly List<User> _items = [];

    public IReadOnlyList<User> Items => _items;

    public void Add(User user) => _items.Add(user);

    public Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default) =>
        Task.FromResult(_items.FirstOrDefault(user => user.Username == username));

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_items.FirstOrDefault(user => user.Id == id));
}
