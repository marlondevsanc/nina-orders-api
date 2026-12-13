using Nina.Application.Common.Validation;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Paging;
using Nina.Application.Reports.Queries;

namespace Nina.Application.Reports.Handlers;

/// <summary>Informe de pedidos. Exige rol <c>Admin</c> (§12.3 de FASE 1).</summary>
public sealed class GetOrdersReportHandler(IReportQueries reports, ICurrentUser currentUser)
    : IQueryHandler<GetOrdersReportQuery, PagedResult<OrderReportRow>>
{
    public async ValueTask<PagedResult<OrderReportRow>> Handle(
        GetOrdersReportQuery query,
        CancellationToken cancellationToken)
    {
        currentUser.EnsureAdmin();
        query.EnsureValid();

        var filter = new OrderReportFilter(
            query.FromUtc,
            query.ToUtc,
            query.Status,
            query.PaymentStatus,
            query.ClientId,
            query.Search,
            query.Sort,
            query.Descending,
            query.Page,
            query.PageSize);

        return await reports.GetOrdersAsync(filter, cancellationToken);
    }
}
