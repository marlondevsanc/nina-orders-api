using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Exceptions;
using Nina.Application.Common.Financials;
using Nina.Application.Common.Validation;
using Nina.Application.Payments.Commands;
using Nina.Application.Payments.Dtos;
using Nina.Domain.Payments;

namespace Nina.Application.Payments.Handlers;

/// <summary>
/// Anula el pago y recalcula la posición financiera del pedido excluyéndolo de los cobros
/// activos, en una sola transacción (§5.7). Operación sensible: exige usuario autenticado
/// con rol <c>Admin</c> (D-17) y registra <c>VoidedBy</c> desde <c>ICurrentUser</c>.
/// </summary>
public sealed class VoidPaymentHandler(
    IPaymentRepository payments,
    IOrderRepository orders,
    IDateTime clock,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork)
    : ICommandHandler<VoidPaymentCommand, PaymentDto>
{
    public async ValueTask<PaymentDto> Handle(VoidPaymentCommand command, CancellationToken cancellationToken)
    {
        currentUser.EnsureAdmin();
        command.EnsureValid();

        var payment = await payments.GetByIdAsync(command.PaymentId, cancellationToken)
            ?? throw new NotFoundException("payment.not_found", $"No existe el pago {command.PaymentId}.");

        payment.Void(clock.UtcNow, currentUser.UserId, command.Reason);

        var orderPayments = await payments.ListByOrderIdAsync(payment.OrderId, cancellationToken);
        var (active, refunds) = PaymentTotals.Compute(WithPayment(orderPayments, payment));

        var order = await orders.GetByIdAsync(payment.OrderId, cancellationToken)
            ?? throw new NotFoundException("order.not_found", $"No existe el pedido {payment.OrderId}.");

        order.ApplyFinancialUpdate(active, refunds);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return PaymentDto.From(payment);
    }

    /// <summary>Usa la instancia mutada aunque el repositorio devuelva copias distintas.</summary>
    private static IEnumerable<Payment> WithPayment(IReadOnlyList<Payment> orderPayments, Payment updated) =>
        orderPayments.Select(existing => existing.Id == updated.Id ? updated : existing);
}
