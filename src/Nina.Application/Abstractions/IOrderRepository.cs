using Nina.Application.Common.Paging;
using Nina.Domain.Orders;

namespace Nina.Application.Abstractions;

/// <summary>
/// Contrato de persistencia del agregado Order. No es propietario de pagos ni devoluciones
/// (son agregados independientes, §6.3): las consultas financieras de un pedido se hacen
/// contra <see cref="IPaymentRepository"/> en el mismo UnitOfWork.
/// </summary>
public interface IOrderRepository
{
    Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Order?> GetByNumberAsync(string orderNumber, CancellationToken cancellationToken = default);

    Task AddAsync(Order order, CancellationToken cancellationToken = default);

    Task<PagedResult<Order>> ListAsync(OrderListFilter filter, CancellationToken cancellationToken = default);

    /// <summary>
    /// Secuencia del número visible de pedido (D-07). La aporta la persistencia
    /// (secuencia en base de datos); Application la compone con <c>OrderNumber.ForSequence</c>.
    /// </summary>
    Task<long> GetNextOrderNumberSequenceAsync(CancellationToken cancellationToken = default);
}

/// <summary>Filtro de listado de pedidos (§12.1).</summary>
public sealed record OrderListFilter(
    OrderStatus? Status,
    PaymentStatus? PaymentStatus,
    Guid? ClientId,
    DateTimeOffset? From,
    DateTimeOffset? To,
    string? Search,
    string? Sort,
    bool Descending,
    int Page,
    int PageSize);
