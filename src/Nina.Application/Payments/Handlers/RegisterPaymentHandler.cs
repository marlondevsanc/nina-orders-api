using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Exceptions;
using Nina.Application.Common.Financials;
using Nina.Application.Common.Validation;
using Nina.Application.Payments.Commands;
using Nina.Application.Payments.Dtos;
using Nina.Domain.Common;
using Nina.Domain.Orders;
using Nina.Domain.Payments;

namespace Nina.Application.Payments.Handlers;

/// <summary>
/// Registra el pago y recalcula el estado financiero del pedido en la MISMA transacción
/// (§5.7): el agregado Order se toca explícitamente con <c>ApplyFinancialUpdate</c>, que
/// incrementa su <c>RowVersion</c> (§18.9). Un solo <c>SaveChangesAsync</c> por caso de uso.
/// </summary>
public sealed class RegisterPaymentHandler(
    IOrderRepository orders,
    IPaymentRepository payments,
    IDateTime clock,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork)
    : ICommandHandler<RegisterPaymentCommand, PaymentDto>
{
    public async ValueTask<PaymentDto> Handle(RegisterPaymentCommand command, CancellationToken cancellationToken)
    {
        command.EnsureValid();

        var order = await orders.GetByIdAsync(command.OrderId, cancellationToken)
            ?? throw new NotFoundException("order.not_found", $"No existe el pedido {command.OrderId}.");

        var orderPayments = await payments.ListByOrderIdAsync(order.Id, cancellationToken);
        var (active, refunds) = PaymentTotals.Compute(orderPayments);

        Money amount = command.Amount;
        order.EnsureCanRegisterPayment(amount, active, refunds);

        var payment = Payment.Create(order.Id, amount, command.Method, clock.UtcNow, command.Reference, currentUser.UserId);
        order.ApplyFinancialUpdate(active + payment.Amount, refunds);

        await payments.AddAsync(payment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return PaymentDto.From(payment);
    }
}
