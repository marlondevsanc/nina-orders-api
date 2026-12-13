using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Exceptions;
using Nina.Application.Common.Financials;
using Nina.Application.Common.Validation;
using Nina.Application.Payments.Commands;
using Nina.Application.Payments.Dtos;
using Nina.Domain.Common;
using Nina.Domain.Payments;

namespace Nina.Application.Payments.Handlers;

/// <summary>
/// Registra la devolución sobre el agregado Payment y recalcula el estado financiero del
/// pedido (las devoluciones incrementan el saldo por cobrar, §18.2) en una sola transacción.
/// Operación sensible: exige usuario autenticado con rol <c>Admin</c> (D-17) y registra
/// <c>CreatedBy</c> desde <c>ICurrentUser</c>.
/// </summary>
public sealed class RegisterRefundHandler(
    IPaymentRepository payments,
    IOrderRepository orders,
    IDateTime clock,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork)
    : ICommandHandler<RegisterRefundCommand, RefundDto>
{
    public async ValueTask<RefundDto> Handle(RegisterRefundCommand command, CancellationToken cancellationToken)
    {
        currentUser.EnsureAdmin();
        command.EnsureValid();

        var payment = await payments.GetByIdAsync(command.PaymentId, cancellationToken)
            ?? throw new NotFoundException("payment.not_found", $"No existe el pago {command.PaymentId}.");

        Money amount = command.Amount;
        var refund = payment.RegisterRefund(amount, clock.UtcNow, command.Reason, currentUser.UserId);

        var orderPayments = await payments.ListByOrderIdAsync(payment.OrderId, cancellationToken);
        var (active, refunds) = PaymentTotals.Compute(WithPayment(orderPayments, payment));

        var order = await orders.GetByIdAsync(payment.OrderId, cancellationToken)
            ?? throw new NotFoundException("order.not_found", $"No existe el pedido {payment.OrderId}.");

        order.ApplyFinancialUpdate(active, refunds);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return RefundDto.From(refund);
    }

    /// <summary>Usa la instancia mutada aunque el repositorio devuelva copias distintas.</summary>
    private static IEnumerable<Payment> WithPayment(IReadOnlyList<Payment> orderPayments, Payment updated) =>
        orderPayments.Select(existing => existing.Id == updated.Id ? updated : existing);
}
