using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Paging;
using Nina.Application.Common.Validation;
using Nina.Application.Orders.Dtos;
using Nina.Application.Orders.Queries;

namespace Nina.Application.Orders.Handlers;

public sealed class ListOrdersHandler(IOrderRepository orders)
    : IQueryHandler<ListOrdersQuery, PagedResult<OrderListItemDto>>
{
    public async ValueTask<PagedResult<OrderListItemDto>> Handle(ListOrdersQuery query, CancellationToken cancellationToken)
    {
        query.EnsureValid();

        var filter = new OrderListFilter(
            query.Status,
            query.PaymentStatus,
            query.ClientId,
            query.From,
            query.To,
            query.Search,
            query.Sort,
            query.Descending,
            query.Page,
            query.PageSize);

        var result = await orders.ListAsync(filter, cancellationToken);

        return new PagedResult<OrderListItemDto>(
            result.Items.Select(OrderListItemDto.From).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }
}
