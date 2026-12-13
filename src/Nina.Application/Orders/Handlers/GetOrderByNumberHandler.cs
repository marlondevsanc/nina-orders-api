using Nina.Application.Orders.Queries;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Exceptions;
using Nina.Application.Common.Validation;
using Nina.Application.Orders.Dtos;
using Nina.Domain.Orders;

namespace Nina.Application.Orders.Handlers;

public sealed class GetOrderByNumberHandler(
    IOrderRepository orders,
    IPaymentRepository payments)
    : IQueryHandler<GetOrderByNumberQuery, OrderDetailDto>
{
    public async ValueTask<OrderDetailDto> Handle(GetOrderByNumberQuery query, CancellationToken cancellationToken)
    {
        query.EnsureValid();

        var number = OrderNumber.Parse(query.OrderNumber);

        var order = await orders.GetByNumberAsync(number.Value, cancellationToken)
            ?? throw new NotFoundException("order.not_found", $"No existe el pedido {number.Value}.");

        var orderPayments = await payments.ListByOrderIdAsync(order.Id, cancellationToken);

        return OrderDetailDto.From(order, orderPayments);
    }
}
