using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Exceptions;
using Nina.Application.Common.Validation;
using Nina.Application.Orders.Commands;
using Nina.Application.Orders.Dtos;

namespace Nina.Application.Orders.Handlers;

public sealed class ChangeOrderStatusHandler(
    IOrderRepository orders,
    IPaymentRepository payments,
    IDateTime clock,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ChangeOrderStatusCommand, OrderDetailDto>
{
    public async ValueTask<OrderDetailDto> Handle(ChangeOrderStatusCommand command, CancellationToken cancellationToken)
    {
        command.EnsureValid();

        var order = await orders.GetByIdAsync(command.OrderId, cancellationToken)
            ?? throw new NotFoundException("order.not_found", $"No existe el pedido {command.OrderId}.");

        order.ChangeStatus(command.ToStatus, clock.UtcNow, currentUser.UserId, command.Reason);

        var orderPayments = await payments.ListByOrderIdAsync(order.Id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return OrderDetailDto.From(order, orderPayments);
    }
}
