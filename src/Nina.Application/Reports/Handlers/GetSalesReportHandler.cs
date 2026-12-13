using Nina.Application.Common.Validation;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Reporting;
using Nina.Application.Reports.Queries;

namespace Nina.Application.Reports.Handlers;

/// <summary>
/// Informe de ventas por período. Exige rol <c>Admin</c> (§12.3 de FASE 1) y aplica
/// D-06: <c>SalesCount</c>/<c>SalesTotal</c> siguen la base elegida en <c>basis</c>.
/// </summary>
public sealed class GetSalesReportHandler(ISalesQueries sales, ICurrentUser currentUser)
    : IQueryHandler<GetSalesReportQuery, IReadOnlyList<SalesReportDto>>
{
    public async ValueTask<IReadOnlyList<SalesReportDto>> Handle(
        GetSalesReportQuery query,
        CancellationToken cancellationToken)
    {
        currentUser.EnsureAdmin();
        query.EnsureValid();

        var daily = await sales.GetDailyAsync(query.FromUtc, query.ToUtc, cancellationToken);

        return ReportPeriodAggregator.Aggregate(daily, query.Granularity)
            .Select(row => new SalesReportDto(
                row.Period,
                row.OrdersRegistered,
                row.OrdersRegisteredTotal,
                row.OrdersDelivered,
                row.OrdersDeliveredTotal,
                row.GrossCollections,
                row.Refunds,
                row.NetIncome,
                query.Basis,
                query.Basis == SalesBasis.Delivered ? row.OrdersDelivered : row.OrdersRegistered,
                query.Basis == SalesBasis.Delivered ? row.OrdersDeliveredTotal : row.OrdersRegisteredTotal))
            .ToList();
    }
}
