using Nina.Application.Abstractions;
using Nina.Application.Common.Paging;

namespace Nina.UnitTests.Application.Fakes;

/// <summary>Puerto de lectura de ventas: devuelve las filas configuradas y registra el rango pedido.</summary>
internal sealed class FakeSalesQueries : ISalesQueries
{
    public List<DailySalesRow> Daily { get; } = [];

    public OrderBalancesRow Balances { get; set; } = new(0m, 0m);

    public (DateTimeOffset From, DateTimeOffset To)? LastRange { get; private set; }

    public Task<IReadOnlyList<DailySalesRow>> GetDailyAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default)
    {
        LastRange = (fromUtc, toUtc);
        return Task.FromResult<IReadOnlyList<DailySalesRow>>(Daily.ToList());
    }

    public Task<OrderBalancesRow> GetOrderBalancesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Balances);
}

internal sealed class FakeDashboardQueries : IDashboardQueries
{
    public int ScheduledDeliveries { get; set; }

    public (DateTimeOffset From, DateTimeOffset To)? LastRange { get; private set; }

    public Task<int> CountScheduledDeliveriesAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default)
    {
        LastRange = (fromUtc, toUtc);
        return Task.FromResult(ScheduledDeliveries);
    }
}

internal sealed class FakeReportQueries : IReportQueries
{
    public PagedResult<OrderReportRow> Orders { get; set; } = new([], 1, 20, 0);

    public PagedResult<PaymentReportRow> Payments { get; set; } = new([], 1, 20, 0);

    public PagedResult<RefundReportRow> Refunds { get; set; } = new([], 1, 20, 0);

    public OrderReportFilter? LastOrderFilter { get; private set; }

    public PaymentReportFilter? LastPaymentFilter { get; private set; }

    public RefundReportFilter? LastRefundFilter { get; private set; }

    public Task<PagedResult<OrderReportRow>> GetOrdersAsync(
        OrderReportFilter filter,
        CancellationToken cancellationToken = default)
    {
        LastOrderFilter = filter;
        return Task.FromResult(Orders);
    }

    public Task<PagedResult<PaymentReportRow>> GetPaymentsAsync(
        PaymentReportFilter filter,
        CancellationToken cancellationToken = default)
    {
        LastPaymentFilter = filter;
        return Task.FromResult(Payments);
    }

    public Task<PagedResult<RefundReportRow>> GetRefundsAsync(
        RefundReportFilter filter,
        CancellationToken cancellationToken = default)
    {
        LastRefundFilter = filter;
        return Task.FromResult(Refunds);
    }
}
