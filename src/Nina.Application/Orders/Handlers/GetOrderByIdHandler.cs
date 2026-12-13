using Nina.Application.Orders.Queries;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Exceptions;
using Nina.Application.Common.Validation;
using Nina.Application.Orders.Dtos;

namespace Nina.Application.Orders.Handlers;

public sealed class GetOrderByIdHandler(
    IOrderRepository orders,
    IPaymentRepository payments)
    : IQueryHandler<GetOrderByIdQuery, OrderDetailDto>
{
    public async ValueTask<OrderDetailDto> Handle(GetOrderByIdQuery query, CancellationToken cancellationToken)
    {
        query.EnsureValid();

        var order = await orders.GetByIdAsync(query.OrderId, cancellationToken)
            ?? throw new NotFoundException("order.not_found", $"No existe el pedido {query.OrderId}.");

        var orderPayments = await payments.ListByOrderIdAsync(order.Id, cancellationToken);

        return OrderDetailDto.From(order, orderPayments);
    }
}
