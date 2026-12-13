using Nina.Application.Common.Validation;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Reporting;
using Nina.Application.Sales.Dtos;
using Nina.Application.Sales.Queries;

namespace Nina.Application.Sales.Handlers;

/// <summary>
/// Serie de ingresos por período. Exige rol <c>Admin</c> (§12.3 de FASE 1) y aplica
/// D-06: <c>SalesCount</c>/<c>SalesTotal</c> siguen la base elegida en <c>basis</c>.
/// </summary>
public sealed class GetIncomeSeriesHandler(ISalesQueries sales, ICurrentUser currentUser)
    : IQueryHandler<GetIncomeSeriesQuery, IReadOnlyList<IncomeSeriesDto>>
{
    public async ValueTask<IReadOnlyList<IncomeSeriesDto>> Handle(
        GetIncomeSeriesQuery query,
        CancellationToken cancellationToken)
    {
        currentUser.EnsureAdmin();
        query.EnsureValid();

        var daily = await sales.GetDailyAsync(query.FromUtc, query.ToUtc, cancellationToken);

        return ReportPeriodAggregator.Aggregate(daily, query.Granularity)
            .Select(row => new IncomeSeriesDto(
                row.Period,
                row.OrdersRegistered,
                row.OrdersRegisteredTotal,
                row.GrossCollections,
                row.Refunds,
                row.NetIncome,
                query.Basis,
                query.Basis == SalesBasis.Delivered ? row.OrdersDelivered : row.OrdersRegistered,
                query.Basis == SalesBasis.Delivered ? row.OrdersDeliveredTotal : row.OrdersRegisteredTotal))
            .ToList();
    }
}
