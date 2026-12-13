using Nina.Application.Abstractions;
using Nina.Application.Clients.Commands;
using Nina.Application.Clients.Dtos;
using Nina.Application.Clients.Handlers;
using Nina.Application.Common.Exceptions;
using Nina.Application.Common.Reporting;
using Nina.Application.Products.Commands;
using Nina.Application.Products.Dtos;
using Nina.Application.Products.Handlers;
using Nina.Application.Reports.Handlers;
using Nina.Application.Reports.Queries;
using Nina.Application.Sales.Handlers;
using Nina.Application.Sales.Queries;
using Nina.Domain.Users;
using Nina.UnitTests.Application.Fakes;
using Shouldly;

namespace Nina.UnitTests.Application;

/// <summary>
/// Matriz de autorización de las operaciones que FASE 1 asigna al rol <c>Admin</c>
/// (§12.2 commands, §12.3 queries, §11.1) y que no estaban cubiertas en FASE 4.1:
/// para cada operación se prueban Admin (permitido), Operator (403) y no autenticado
/// (401), verificando además que no se escribe nada cuando se rechaza.
/// Anulaciones y devoluciones (D-17) se prueban en <c>PaymentUseCaseTests</c>.
/// </summary>
public class AdminAuthorizationTests
{
    private static readonly DateTimeOffset From = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset To = new(2026, 7, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly InMemoryClientRepository _clients = new();
    private readonly InMemoryProductRepository _products = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeSalesQueries _sales = new();
    private readonly FakeReportQueries _reports = new();

    private readonly FakeCurrentUser _admin = new(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"));
    private readonly FakeCurrentUser _operator = new(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb")) { Role = UserRole.Operator };
    private readonly FakeCurrentUser _guest = new(Guid.Empty) { IsAuthenticated = false, Role = null };

    private async Task<ClientDto> SeedClientAsync()
    {
        var created = await new CreateClientHandler(_clients, _unitOfWork)
            .Handle(new CreateClientCommand("Ana López", "8888-0000", null, null), TestContext.Current.CancellationToken);
        _unitOfWork.Reset();
        return created;
    }

    private async Task<ProductDto> SeedProductAsync()
    {
        var created = await new CreateProductHandler(_products, _admin, _unitOfWork)
            .Handle(new CreateProductCommand("Pollo asado", 150m, null), TestContext.Current.CancellationToken);
        _unitOfWork.Reset();
        return created;
    }

    private void SeedDailyRow() =>
        _sales.Daily.Add(new DailySalesRow(new DateOnly(2026, 6, 1), 2, 500m, 1, 250m, 300m, 50m));

    // ---------------------------------------------------------------- Clients (§12.2)

    [Fact]
    public async Task DeactivateClient_as_admin_is_allowed()
    {
        var client = await SeedClientAsync();

        var result = await new DeactivateClientHandler(_clients, _admin, _unitOfWork)
            .Handle(new DeactivateClientCommand(client.ClientId), TestContext.Current.CancellationToken);

        result.IsActive.ShouldBeFalse();
        _clients.Items.Single().IsActive.ShouldBeFalse();
        _unitOfWork.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task DeactivateClient_as_operator_is_forbidden()
    {
        var client = await SeedClientAsync();

        var exception = await Should.ThrowAsync<AuthorizationException>(
            () => new DeactivateClientHandler(_clients, _operator, _unitOfWork)
                .Handle(new DeactivateClientCommand(client.ClientId), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.forbidden");
        _clients.Items.Single().IsActive.ShouldBeTrue();
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task DeactivateClient_unauthenticated_is_rejected()
    {
        var client = await SeedClientAsync();

        var exception = await Should.ThrowAsync<AuthenticationException>(
            () => new DeactivateClientHandler(_clients, _guest, _unitOfWork)
                .Handle(new DeactivateClientCommand(client.ClientId), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.unauthenticated");
        _clients.Items.Single().IsActive.ShouldBeTrue();
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    // ---------------------------------------------------------------- Products (§11.1/§12.2)

    [Fact]
    public async Task CreateProduct_as_admin_is_allowed()
    {
        var result = await new CreateProductHandler(_products, _admin, _unitOfWork)
            .Handle(new CreateProductCommand("Pollo asado", 150m, null), TestContext.Current.CancellationToken);

        result.Name.ShouldBe("Pollo asado");
        _products.Items.Count.ShouldBe(1);
        _unitOfWork.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task CreateProduct_as_operator_is_forbidden()
    {
        var exception = await Should.ThrowAsync<AuthorizationException>(
            () => new CreateProductHandler(_products, _operator, _unitOfWork)
                .Handle(new CreateProductCommand("Pollo asado", 150m, null), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.forbidden");
        _products.Items.ShouldBeEmpty();
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateProduct_unauthenticated_is_rejected()
    {
        var exception = await Should.ThrowAsync<AuthenticationException>(
            () => new CreateProductHandler(_products, _guest, _unitOfWork)
                .Handle(new CreateProductCommand("Pollo asado", 150m, null), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.unauthenticated");
        _products.Items.ShouldBeEmpty();
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task UpdateProduct_as_admin_is_allowed()
    {
        var product = await SeedProductAsync();

        var result = await new UpdateProductHandler(_products, _admin, _unitOfWork)
            .Handle(new UpdateProductCommand(product.ProductId, "Pollo asado especial", 175m, null), TestContext.Current.CancellationToken);

        result.UnitPrice.ShouldBe(175m);
        _products.Items.Single().UnitPrice.Amount.ShouldBe(175m);
        _unitOfWork.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task UpdateProduct_as_operator_is_forbidden()
    {
        var product = await SeedProductAsync();

        var exception = await Should.ThrowAsync<AuthorizationException>(
            () => new UpdateProductHandler(_products, _operator, _unitOfWork)
                .Handle(new UpdateProductCommand(product.ProductId, "Otro nombre", 999m, null), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.forbidden");
        _products.Items.Single().UnitPrice.Amount.ShouldBe(150m);
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task UpdateProduct_unauthenticated_is_rejected()
    {
        var product = await SeedProductAsync();

        var exception = await Should.ThrowAsync<AuthenticationException>(
            () => new UpdateProductHandler(_products, _guest, _unitOfWork)
                .Handle(new UpdateProductCommand(product.ProductId, "Otro nombre", 999m, null), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.unauthenticated");
        _products.Items.Single().UnitPrice.Amount.ShouldBe(150m);
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task DeactivateProduct_as_admin_is_allowed()
    {
        var product = await SeedProductAsync();

        var result = await new DeactivateProductHandler(_products, _admin, _unitOfWork)
            .Handle(new DeactivateProductCommand(product.ProductId), TestContext.Current.CancellationToken);

        result.IsActive.ShouldBeFalse();
        _unitOfWork.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task DeactivateProduct_as_operator_is_forbidden()
    {
        var product = await SeedProductAsync();

        var exception = await Should.ThrowAsync<AuthorizationException>(
            () => new DeactivateProductHandler(_products, _operator, _unitOfWork)
                .Handle(new DeactivateProductCommand(product.ProductId), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.forbidden");
        _products.Items.Single().IsActive.ShouldBeTrue();
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task DeactivateProduct_unauthenticated_is_rejected()
    {
        var product = await SeedProductAsync();

        var exception = await Should.ThrowAsync<AuthenticationException>(
            () => new DeactivateProductHandler(_products, _guest, _unitOfWork)
                .Handle(new DeactivateProductCommand(product.ProductId), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.unauthenticated");
        _products.Items.Single().IsActive.ShouldBeTrue();
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task ActivateProduct_as_admin_is_allowed()
    {
        var product = await SeedProductAsync();
        await new DeactivateProductHandler(_products, _admin, _unitOfWork)
            .Handle(new DeactivateProductCommand(product.ProductId), TestContext.Current.CancellationToken);
        _unitOfWork.Reset();

        var result = await new ActivateProductHandler(_products, _admin, _unitOfWork)
            .Handle(new ActivateProductCommand(product.ProductId), TestContext.Current.CancellationToken);

        result.IsActive.ShouldBeTrue();
        _unitOfWork.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task ActivateProduct_as_operator_is_forbidden()
    {
        var product = await SeedProductAsync();
        await new DeactivateProductHandler(_products, _admin, _unitOfWork)
            .Handle(new DeactivateProductCommand(product.ProductId), TestContext.Current.CancellationToken);
        _unitOfWork.Reset();

        var exception = await Should.ThrowAsync<AuthorizationException>(
            () => new ActivateProductHandler(_products, _operator, _unitOfWork)
                .Handle(new ActivateProductCommand(product.ProductId), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.forbidden");
        _products.Items.Single().IsActive.ShouldBeFalse();
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task ActivateProduct_unauthenticated_is_rejected()
    {
        var product = await SeedProductAsync();
        await new DeactivateProductHandler(_products, _admin, _unitOfWork)
            .Handle(new DeactivateProductCommand(product.ProductId), TestContext.Current.CancellationToken);
        _unitOfWork.Reset();

        var exception = await Should.ThrowAsync<AuthenticationException>(
            () => new ActivateProductHandler(_products, _guest, _unitOfWork)
                .Handle(new ActivateProductCommand(product.ProductId), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.unauthenticated");
        _products.Items.Single().IsActive.ShouldBeFalse();
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    // ---------------------------------------------------------------- Sales/Reports (§12.3)

    [Fact]
    public async Task GetSalesSummary_as_admin_is_allowed_with_default_registered_basis()
    {
        SeedDailyRow();

        var result = await new GetSalesSummaryHandler(_sales, _admin)
            .Handle(new GetSalesSummaryQuery(From, To), TestContext.Current.CancellationToken);

        result.Basis.ShouldBe(SalesBasis.Registered);
        result.SalesCount.ShouldBe(2);
        result.SalesTotal.ShouldBe(500m);
    }

    [Fact]
    public async Task GetSalesSummary_as_operator_is_forbidden()
    {
        SeedDailyRow();

        var exception = await Should.ThrowAsync<AuthorizationException>(
            () => new GetSalesSummaryHandler(_sales, _operator)
                .Handle(new GetSalesSummaryQuery(From, To), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.forbidden");
        _sales.LastRange.ShouldBeNull();
    }

    [Fact]
    public async Task GetSalesSummary_unauthenticated_is_rejected()
    {
        SeedDailyRow();

        var exception = await Should.ThrowAsync<AuthenticationException>(
            () => new GetSalesSummaryHandler(_sales, _guest)
                .Handle(new GetSalesSummaryQuery(From, To), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.unauthenticated");
        _sales.LastRange.ShouldBeNull();
    }

    [Fact]
    public async Task GetIncomeSeries_as_admin_is_allowed()
    {
        SeedDailyRow();

        var result = await new GetIncomeSeriesHandler(_sales, _admin)
            .Handle(new GetIncomeSeriesQuery(From, To), TestContext.Current.CancellationToken);

        result.Count.ShouldBe(1);
        result.Single().SalesCount.ShouldBe(2);
    }

    [Fact]
    public async Task GetIncomeSeries_as_operator_is_forbidden()
    {
        var exception = await Should.ThrowAsync<AuthorizationException>(
            () => new GetIncomeSeriesHandler(_sales, _operator)
                .Handle(new GetIncomeSeriesQuery(From, To), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.forbidden");
        _sales.LastRange.ShouldBeNull();
    }

    [Fact]
    public async Task GetIncomeSeries_unauthenticated_is_rejected()
    {
        var exception = await Should.ThrowAsync<AuthenticationException>(
            () => new GetIncomeSeriesHandler(_sales, _guest)
                .Handle(new GetIncomeSeriesQuery(From, To), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.unauthenticated");
        _sales.LastRange.ShouldBeNull();
    }

    [Fact]
    public async Task GetSalesReport_as_admin_is_allowed()
    {
        SeedDailyRow();

        var result = await new GetSalesReportHandler(_sales, _admin)
            .Handle(new GetSalesReportQuery(From, To), TestContext.Current.CancellationToken);

        result.Count.ShouldBe(1);
        result.Single().SalesTotal.ShouldBe(500m);
    }

    [Fact]
    public async Task GetSalesReport_as_operator_is_forbidden()
    {
        var exception = await Should.ThrowAsync<AuthorizationException>(
            () => new GetSalesReportHandler(_sales, _operator)
                .Handle(new GetSalesReportQuery(From, To), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.forbidden");
        _sales.LastRange.ShouldBeNull();
    }

    [Fact]
    public async Task GetSalesReport_unauthenticated_is_rejected()
    {
        var exception = await Should.ThrowAsync<AuthenticationException>(
            () => new GetSalesReportHandler(_sales, _guest)
                .Handle(new GetSalesReportQuery(From, To), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.unauthenticated");
        _sales.LastRange.ShouldBeNull();
    }

    [Fact]
    public async Task GetOrdersReport_as_admin_is_allowed()
    {
        var result = await new GetOrdersReportHandler(_reports, _admin)
            .Handle(new GetOrdersReportQuery(From, To), TestContext.Current.CancellationToken);

        result.TotalCount.ShouldBe(0);
        _reports.LastOrderFilter.ShouldNotBeNull();
    }

    [Fact]
    public async Task GetOrdersReport_as_operator_is_forbidden()
    {
        var exception = await Should.ThrowAsync<AuthorizationException>(
            () => new GetOrdersReportHandler(_reports, _operator)
                .Handle(new GetOrdersReportQuery(From, To), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.forbidden");
        _reports.LastOrderFilter.ShouldBeNull();
    }

    [Fact]
    public async Task GetOrdersReport_unauthenticated_is_rejected()
    {
        var exception = await Should.ThrowAsync<AuthenticationException>(
            () => new GetOrdersReportHandler(_reports, _guest)
                .Handle(new GetOrdersReportQuery(From, To), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.unauthenticated");
        _reports.LastOrderFilter.ShouldBeNull();
    }

    [Fact]
    public async Task GetPaymentsReport_as_admin_is_allowed()
    {
        var result = await new GetPaymentsReportHandler(_reports, _admin)
            .Handle(new GetPaymentsReportQuery(From, To), TestContext.Current.CancellationToken);

        result.TotalCount.ShouldBe(0);
        _reports.LastPaymentFilter.ShouldNotBeNull();
    }

    [Fact]
    public async Task GetPaymentsReport_as_operator_is_forbidden()
    {
        var exception = await Should.ThrowAsync<AuthorizationException>(
            () => new GetPaymentsReportHandler(_reports, _operator)
                .Handle(new GetPaymentsReportQuery(From, To), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.forbidden");
        _reports.LastPaymentFilter.ShouldBeNull();
    }

    [Fact]
    public async Task GetPaymentsReport_unauthenticated_is_rejected()
    {
        var exception = await Should.ThrowAsync<AuthenticationException>(
            () => new GetPaymentsReportHandler(_reports, _guest)
                .Handle(new GetPaymentsReportQuery(From, To), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.unauthenticated");
        _reports.LastPaymentFilter.ShouldBeNull();
    }

    [Fact]
    public async Task GetRefundsReport_as_admin_is_allowed()
    {
        var result = await new GetRefundsReportHandler(_reports, _admin)
            .Handle(new GetRefundsReportQuery(From, To), TestContext.Current.CancellationToken);

        result.TotalCount.ShouldBe(0);
        _reports.LastRefundFilter.ShouldNotBeNull();
    }

    [Fact]
    public async Task GetRefundsReport_as_operator_is_forbidden()
    {
        var exception = await Should.ThrowAsync<AuthorizationException>(
            () => new GetRefundsReportHandler(_reports, _operator)
                .Handle(new GetRefundsReportQuery(From, To), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.forbidden");
        _reports.LastRefundFilter.ShouldBeNull();
    }

    [Fact]
    public async Task GetRefundsReport_unauthenticated_is_rejected()
    {
        var exception = await Should.ThrowAsync<AuthenticationException>(
            () => new GetRefundsReportHandler(_reports, _guest)
                .Handle(new GetRefundsReportQuery(From, To), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.unauthenticated");
        _reports.LastRefundFilter.ShouldBeNull();
    }
}
