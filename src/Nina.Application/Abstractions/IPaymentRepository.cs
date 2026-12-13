using Nina.Domain.Payments;

namespace Nina.Application.Abstractions;

/// <summary>
/// Contrato de persistencia del agregado Payment (independiente de Order, ligado por OrderId).
/// <see cref="ListByOrderIdAsync"/> devuelve cada pago con sus devoluciones cargadas:
/// es la carga completa del agregado raíz Payment.
/// </summary>
public interface IPaymentRepository
{
    Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task AddAsync(Payment payment, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Payment>> ListByOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default);
}
