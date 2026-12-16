using Microsoft.EntityFrameworkCore;
using Nina.Application.Abstractions;
using Nina.Domain.Payments;

namespace Nina.Infrastructure.Persistence.Repositories;

public sealed class PaymentRepository(NinaDbContext context) : IPaymentRepository
{
    public Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Payments
            .Include(payment => payment.Refunds)
            .FirstOrDefaultAsync(payment => payment.Id == id, cancellationToken);

    public async Task AddAsync(Payment payment, CancellationToken cancellationToken = default) =>
        await context.Payments.AddAsync(payment, cancellationToken);

    public async Task<IReadOnlyList<Payment>> ListByOrderIdAsync(
        Guid orderId,
        CancellationToken cancellationToken = default) =>
        await context.Payments
            .Include(payment => payment.Refunds)
            .Where(payment => payment.OrderId == orderId)
            .OrderBy(payment => payment.PaidAt)
            .ThenBy(payment => payment.Id)
            .ToListAsync(cancellationToken);
}
