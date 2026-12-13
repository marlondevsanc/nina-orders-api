using Nina.Application.Common.Paging;
using Nina.Application.Abstractions;
using Nina.Application.Common.Exceptions;
using Nina.Application.Common.Reporting;
using Nina.Application.Dashboard.Handlers;
using Nina.Application.Dashboard.Queries;
using Nina.Application.Reports.Handlers;
using Nina.Application.Reports.Queries;
using Nina.Application.Sales.Handlers;
using Nina.Application.Sales.Queries;
using Nina.UnitTests.Application.Fakes;
using Shouldly;

namespace Nina.UnitTests.Application;

public class SalesDashboardReportTests
{
    private static readonly DateTimeOffset From = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset To = new(2026, 7, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly FakeSalesQueries _sales = new();
    private readonly FakeDashboardQueries _dashboard = new();
    private readonly FakeReportQueries _reports = new();
    private readonly FakeCurrentUser _currentUser = new(Guid.Parse("44444444-4444-4444-4444-444444444444"));

    private void SeedDailyRows()
    {
        _sales.Daily.Add(new DailySalesRow(new DateOnly(2026, 6, 1), 2, 500m, 1, 250m, 300m, 50m));
        _sales.Daily.Add(new DailySalesRow(new DateOnly(2026, 6, 8), 1, 200m, 0, 0m, 100m, 0m));
        _sales.Balances = new OrderBalancesRow(450m, 25m);
    }

    [Fact]
    public async Task GetSalesSummary_sums_flows_and_uses_order_balances()
    {
        SeedDailyRows();
        var handler = new GetSalesSummaryHandler(_sales, _currentUser);

        var result = await handler.Handle(new GetSalesSummaryQuery(From, To), TestContext.Current.CancellationToken);

        result.OrdersRegisteredCount.ShouldBe(3);
        result.OrdersRegisteredTotal.ShouldBe(700m);
        result.OrdersDeliveredCount.ShouldBe(1);
        result.OrdersDeliveredTotal.ShouldBe(250m);
        result.GrossCollections.ShouldBe(400m);
        result.Refunds.ShouldBe(50m);
        result.NetIncome.ShouldBe(350m);
        result.PendingBalances.ShouldBe(450m);
        result.Excess.ShouldBe(25m);
        _sales.LastRange.ShouldBe((From, To));
    }

    [Fact]
    public async Task GetSalesSummary_rejects_invalid_range()
    {
        var handler = new GetSalesSummaryHandler(_sales, _currentUser);

        var exception = await Should.ThrowAsync<ValidationException>(
            () => handler.Handle(new GetSalesSummaryQuery(To, From), TestContext.Current.CancellationToken).AsTask());

        exception.Errors.ShouldContain(error => error.Code == "filter.range_invalid");
        _sales.LastRange.ShouldBeNull();
    }

    [Fact]
    public async Task GetIncomeSeries_by_day_returns_one_row_per_day()
    {
        SeedDailyRows();
        var handler = new GetIncomeSeriesHandler(_sales, _currentUser);

        var result = await handler.Handle(new GetIncomeSeriesQuery(From, To), TestContext.Current.CancellationToken);

        result.Count.ShouldBe(2);
        result[0].Period.ShouldBe(new DateOnly(2026, 6, 1));
        result[0].NetIncome.ShouldBe(250m);
        result[1].Period.ShouldBe(new DateOnly(2026, 6, 8));
    }

    [Fact]
    public async Task GetIncomeSeries_by_week_groups_into_iso_weeks()
    {
        _sales.Daily.Add(new DailySalesRow(new DateOnly(2026, 6, 1), 1, 100m, 0, 0m, 40m, 0m)); // lunes
        _sales.Daily.Add(new DailySalesRow(new DateOnly(2026, 6, 7), 1, 300m, 0, 0m, 60m, 10m)); // domingo de la misma semana
        _sales.Daily.Add(new DailySalesRow(new DateOnly(2026, 6, 8), 1, 50m, 0, 0m, 20m, 0m));  // lunes siguiente

        var handler = new GetIncomeSeriesHandler(_sales, _currentUser);
        var result = await handler.Handle(
            new GetIncomeSeriesQuery(From, To, PeriodGranularity.Week),
            TestContext.Current.CancellationToken);

        result.Count.ShouldBe(2);
        result[0].Period.ShouldBe(new DateOnly(2026, 6, 1));
        result[0].GrossCollections.ShouldBe(100m);
        result[0].OrdersRegisteredTotal.ShouldBe(400m);
        result[1].Period.ShouldBe(new DateOnly(2026, 6, 8));
    }

    [Fact]
    public async Task GetIncomeSeries_by_month_groups_into_calendar_months()
    {
        _sales.Daily.Add(new DailySalesRow(new DateOnly(2026, 6, 15), 1, 100m, 0, 0m, 40m, 0m));
        _sales.Daily.Add(new DailySalesRow(new DateOnly(2026, 6, 30), 1, 200m, 0, 0m, 60m, 0m));
        _sales.Daily.Add(new DailySalesRow(new DateOnly(2026, 7, 2), 1, 50m, 0, 0m, 10m, 0m));

        var handler = new GetIncomeSeriesHandler(_sales, _currentUser);
        var result = await handler.Handle(
            new GetIncomeSeriesQuery(From, new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero), PeriodGranularity.Month),
            TestContext.Current.CancellationToken);

        result.Count.ShouldBe(2);
        result[0].Period.ShouldBe(new DateOnly(2026, 6, 1));
        result[0].GrossCollections.ShouldBe(100m);
        result[1].Period.ShouldBe(new DateOnly(2026, 7, 1));
    }

    [Fact]
    public async Task GetIncomeSeries_rejects_unknown_granularity()
    {
        var handler = new GetIncomeSeriesHandler(_sales, _currentUser);

        var exception = await Should.ThrowAsync<ValidationException>(
            () => handler.Handle(
                new GetIncomeSeriesQuery(From, To, (PeriodGranularity)99),
                TestContext.Current.CancellationToken).AsTask());

        exception.Errors.ShouldContain(error => error.Code == "filter.granularity_invalid");
    }

    [Fact]
    public async Task GetDashboardSummary_combines_sales_balances_and_scheduled_deliveries()
    {
        SeedDailyRows();
        _dashboard.ScheduledDeliveries = 4;
        var handler = new GetDashboardSummaryHandler(_sales, _dashboard);

        var result = await handler.Handle(
            new GetDashboardSummaryQuery(From, new DateTimeOffset(2026, 6, 2, 0, 0, 0, TimeSpan.Zero)),
            TestContext.Current.CancellationToken);

        result.OrdersRegistered.ShouldBe(3);
        result.OrdersRegisteredTotal.ShouldBe(700m);
        result.OrdersDelivered.ShouldBe(1);
        result.ScheduledDeliveries.ShouldBe(4);
        result.PendingBalances.ShouldBe(450m);
        _dashboard.LastRange.ShouldNotBeNull();
    }

    [Fact]
    public async Task GetOrdersReport_forwards_the_filter_and_returns_the_paged_result()
    {
        var expected = new PagedResult<Nina.Application.Abstractions.OrderReportRow>(
            [new Nina.Application.Abstractions.OrderReportRow(
                Guid.NewGuid(), "ORD-2026-000001", "Ana", From, Nina.Domain.Orders.OrderStatus.Pendiente, Nina.Domain.Orders.PaymentStatus.SinPago, 300m)],
            1,
            20,
            1);
        _reports.Orders = expected;

        var handler = new GetOrdersReportHandler(_reports, _currentUser);
        var result = await handler.Handle(
            new GetOrdersReportQuery(
                From,
                To,
                Status: Nina.Domain.Orders.OrderStatus.Pendiente,
                Sort: "registeredAt",
                Page: 1,
                PageSize: 20),
            TestContext.Current.CancellationToken);

        result.ShouldBeSameAs(expected);
        _reports.LastOrderFilter.ShouldNotBeNull();
        _reports.LastOrderFilter.From.ShouldBe(From);
        _reports.LastOrderFilter.To.ShouldBe(To);
        _reports.LastOrderFilter.Status.ShouldBe(Nina.Domain.Orders.OrderStatus.Pendiente);
        _reports.LastOrderFilter.Sort.ShouldBe("registeredAt");
    }

    [Fact]
    public async Task GetOrdersReport_rejects_invalid_page_sort_and_range()
    {
        var handler = new GetOrdersReportHandler(_reports, _currentUser);

        var page = await Should.ThrowAsync<ValidationException>(
            () => handler.Handle(new GetOrdersReportQuery(From, To, Page: -1), TestContext.Current.CancellationToken).AsTask());
        page.Errors.ShouldContain(error => error.Code == "filter.page_invalid");

        var sort = await Should.ThrowAsync<ValidationException>(
            () => handler.Handle(new GetOrdersReportQuery(From, To, Sort: "client"), TestContext.Current.CancellationToken).AsTask());
        sort.Errors.ShouldContain(error => error.Code == "list.sort_invalid");

        var range = await Should.ThrowAsync<ValidationException>(
            () => handler.Handle(new GetOrdersReportQuery(To, From), TestContext.Current.CancellationToken).AsTask());
        range.Errors.ShouldContain(error => error.Code == "filter.range_invalid");

        _reports.LastOrderFilter.ShouldBeNull();
    }

    [Fact]
    public async Task GetPaymentsReport_and_GetRefundsReport_forward_their_own_date_criteria()
    {
        var handler = new GetPaymentsReportHandler(_reports, _currentUser);
        await handler.Handle(
            new GetPaymentsReportQuery(From, To, Method: Nina.Domain.Payments.PaymentMethod.Tarjeta, Sort: "amount"),
            TestContext.Current.CancellationToken);

        _reports.LastPaymentFilter.ShouldNotBeNull();
        _reports.LastPaymentFilter.From.ShouldBe(From);
        _reports.LastPaymentFilter.Method.ShouldBe(Nina.Domain.Payments.PaymentMethod.Tarjeta);
        _reports.LastPaymentFilter.Sort.ShouldBe("amount");

        var refunds = new GetRefundsReportHandler(_reports, _currentUser);
        await refunds.Handle(new GetRefundsReportQuery(From, To, Page: 2, PageSize: 5), TestContext.Current.CancellationToken);

        _reports.LastRefundFilter.ShouldNotBeNull();
        _reports.LastRefundFilter.Page.ShouldBe(2);
        _reports.LastRefundFilter.PageSize.ShouldBe(5);
    }

    [Fact]
    public async Task GetSalesReport_aggregates_the_period_with_net_income()
    {
        _sales.Daily.Add(new DailySalesRow(new DateOnly(2026, 6, 15), 2, 500m, 1, 250m, 300m, 50m));
        _sales.Daily.Add(new DailySalesRow(new DateOnly(2026, 6, 20), 1, 200m, 0, 0m, 100m, 0m));

        var handler = new GetSalesReportHandler(_sales, _currentUser);
        var result = await handler.Handle(
            new GetSalesReportQuery(From, To, PeriodGranularity.Month),
            TestContext.Current.CancellationToken);

        result.Count.ShouldBe(1);
        var row = result.Single();
        row.Period.ShouldBe(new DateOnly(2026, 6, 1));
        row.OrdersRegistered.ShouldBe(3);
        row.OrdersRegisteredTotal.ShouldBe(700m);
        row.OrdersDelivered.ShouldBe(1);
        row.GrossCollections.ShouldBe(400m);
        row.Refunds.ShouldBe(50m);
        row.NetIncome.ShouldBe(350m);
    }

    // ---------------------------------------------------------------- D-06 — base de ventas

    [Fact]
    public async Task GetSalesSummary_defaults_to_registered_basis_and_exposes_both_series()
    {
        SeedDailyRows();

        var handler = new GetSalesSummaryHandler(_sales, _currentUser);
        var result = await handler.Handle(new GetSalesSummaryQuery(From, To), TestContext.Current.CancellationToken);

        result.Basis.ShouldBe(SalesBasis.Registered);
        result.SalesCount.ShouldBe(3);
        result.SalesTotal.ShouldBe(700m);
        result.OrdersDeliveredCount.ShouldBe(1);
        result.OrdersDeliveredTotal.ShouldBe(250m);
    }

    [Fact]
    public async Task GetSalesSummary_with_delivered_basis_reports_delivered_sales()
    {
        SeedDailyRows();

        var handler = new GetSalesSummaryHandler(_sales, _currentUser);
        var result = await handler.Handle(
            new GetSalesSummaryQuery(From, To, SalesBasis.Delivered),
            TestContext.Current.CancellationToken);

        result.Basis.ShouldBe(SalesBasis.Delivered);
        result.SalesCount.ShouldBe(1);
        result.SalesTotal.ShouldBe(250m);
        result.OrdersRegisteredCount.ShouldBe(3);
        result.OrdersRegisteredTotal.ShouldBe(700m);
    }

    [Fact]
    public async Task GetIncomeSeries_with_delivered_basis_reports_delivered_sales_per_period()
    {
        SeedDailyRows();

        var handler = new GetIncomeSeriesHandler(_sales, _currentUser);
        var result = await handler.Handle(
            new GetIncomeSeriesQuery(From, To, Basis: SalesBasis.Delivered),
            TestContext.Current.CancellationToken);

        result.Count.ShouldBe(2);
        result[0].Basis.ShouldBe(SalesBasis.Delivered);
        result[0].SalesCount.ShouldBe(1);
        result[0].SalesTotal.ShouldBe(250m);
        result[0].OrdersRegistered.ShouldBe(2);
        result[1].SalesCount.ShouldBe(0);
    }

    [Fact]
    public async Task GetSalesReport_with_delivered_basis_reports_delivered_sales_per_period()
    {
        _sales.Daily.Add(new DailySalesRow(new DateOnly(2026, 6, 15), 2, 500m, 1, 250m, 300m, 50m));

        var handler = new GetSalesReportHandler(_sales, _currentUser);
        var result = await handler.Handle(
            new GetSalesReportQuery(From, To, PeriodGranularity.Month, SalesBasis.Delivered),
            TestContext.Current.CancellationToken);

        var row = result.Single();
        row.Basis.ShouldBe(SalesBasis.Delivered);
        row.SalesCount.ShouldBe(1);
        row.SalesTotal.ShouldBe(250m);
        row.OrdersRegistered.ShouldBe(2);
    }

    [Fact]
    public async Task GetSalesSummary_rejects_unknown_basis()
    {
        var handler = new GetSalesSummaryHandler(_sales, _currentUser);

        var exception = await Should.ThrowAsync<ValidationException>(
            () => handler.Handle(
                new GetSalesSummaryQuery(From, To, (SalesBasis)99),
                TestContext.Current.CancellationToken).AsTask());

        exception.Errors.ShouldContain(error => error.Code == "filter.basis_invalid");
        _sales.LastRange.ShouldBeNull();
    }
}
