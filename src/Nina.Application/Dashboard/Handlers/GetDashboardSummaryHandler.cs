using Nina.Application.Common.Validation;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Dashboard.Dtos;
using Nina.Application.Dashboard.Queries;

namespace Nina.Application.Dashboard.Handlers;

public sealed class GetDashboardSummaryHandler(ISalesQueries sales, IDashboardQueries dashboard)
    : IQueryHandler<GetDashboardSummaryQuery, DashboardSummaryDto>
{
    public async ValueTask<DashboardSummaryDto> Handle(
        GetDashboardSummaryQuery query,
        CancellationToken cancellationToken)
    {
        query.EnsureValid();

        var daily = await sales.GetDailyAsync(query.FromUtc, query.ToUtc, cancellationToken);
        var balances = await sales.GetOrderBalancesAsync(cancellationToken);
        var scheduled = await dashboard.CountScheduledDeliveriesAsync(query.FromUtc, query.ToUtc, cancellationToken);

        return new DashboardSummaryDto(
            daily.Sum(row => row.OrdersRegistered),
            daily.Sum(row => row.OrdersRegisteredTotal),
            daily.Sum(row => row.OrdersDelivered),
            scheduled,
            balances.PendingBalances);
    }
}
