using Nina.Application.Common.Validation;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Reporting;
using Nina.Application.Sales.Dtos;
using Nina.Application.Sales.Queries;

namespace Nina.Application.Sales.Handlers;

/// <summary>
/// Resumen de ventas del rango. Exige rol <c>Admin</c> (§12.3 de FASE 1) y aplica
/// D-06: <c>SalesCount</c>/<c>SalesTotal</c> siguen la base elegida en el filtro
/// <c>basis</c> (registered por defecto, delivered).
/// </summary>
public sealed class GetSalesSummaryHandler(ISalesQueries sales, ICurrentUser currentUser)
    : IQueryHandler<GetSalesSummaryQuery, SalesSummaryDto>
{
    public async ValueTask<SalesSummaryDto> Handle(GetSalesSummaryQuery query, CancellationToken cancellationToken)
    {
        currentUser.EnsureAdmin();
        query.EnsureValid();

        var daily = await sales.GetDailyAsync(query.FromUtc, query.ToUtc, cancellationToken);
        var balances = await sales.GetOrderBalancesAsync(cancellationToken);

        var gross = daily.Sum(row => row.GrossCollections);
        var refunds = daily.Sum(row => row.Refunds);

        var registeredCount = daily.Sum(row => row.OrdersRegistered);
        var registeredTotal = daily.Sum(row => row.OrdersRegisteredTotal);
        var deliveredCount = daily.Sum(row => row.OrdersDelivered);
        var deliveredTotal = daily.Sum(row => row.OrdersDeliveredTotal);

        var (salesCount, salesTotal) = query.Basis == SalesBasis.Delivered
            ? (deliveredCount, deliveredTotal)
            : (registeredCount, registeredTotal);

        return new SalesSummaryDto(
            registeredCount,
            registeredTotal,
            deliveredCount,
            deliveredTotal,
            gross,
            refunds,
            gross - refunds,
            balances.PendingBalances,
            balances.Excess,
            query.Basis,
            salesCount,
            salesTotal);
    }
}
