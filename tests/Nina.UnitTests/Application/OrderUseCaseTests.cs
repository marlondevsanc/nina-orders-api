using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Exceptions;
using Nina.Application.Orders.Commands;
using Nina.Application.Orders.Handlers;
using Nina.Application.Orders.Queries;
using Nina.Domain.Clients;
using Nina.Domain.Common;
using Nina.Domain.Orders;
using Nina.Domain.Payments;
using Nina.Domain.Products;
using Nina.UnitTests.Application.Fakes;
using Shouldly;

namespace Nina.UnitTests.Application;

public class OrderUseCaseTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private readonly InMemoryOrderRepository _orders = new();
    private readonly InMemoryClientRepository _clients = new();
    private readonly InMemoryProductRepository _products = new();
    private readonly InMemoryPaymentRepository _payments = new();
    private readonly FakeClock _clock = new(Now);
    private readonly FakeCurrentUser _currentUser = new(Guid.Parse("11111111-1111-1111-1111-111111111111"));
    private readonly FakeUnitOfWork _unitOfWork = new();

    private CreateOrderHandler NewCreateHandler() =>
        new(_orders, _clients, _products, _clock, _currentUser, _unitOfWork);

    private async Task<(Guid ClientId, Guid ProductId)> SeedAsync(
        bool activeClient = true,
        bool activeProduct = true,
        decimal price = 150m)
    {
        var client = Client.Create("Ana López", "8888-0000", "Casa #1");
        if (!activeClient)
        {
            client.Deactivate();
        }

        var product = Product.Create("Pollo asado", price);
        if (!activeProduct)
        {
            product.Deactivate();
        }

        await _clients.AddAsync(client);
        await _products.AddAsync(product);
        return (client.Id, product.Id);
    }

    private static CreateOrderCommand Command(Guid clientId, params Guid[] productIds) =>
        new(
            clientId,
            "Casa #1, Managua",
            new DateTimeOffset(2026, 12, 5, 18, 0, 0, TimeSpan.Zero),
            productIds.Select(id => new CreateOrderLineInput(id, 2)).ToList());

    [Fact]
    public async Task CreateOrder_builds_snapshots_number_and_single_transaction()
    {
        var (clientId, productId) = await SeedAsync();

        var result = await NewCreateHandler().Handle(Command(clientId, productId), TestContext.Current.CancellationToken);

        result.OrderNumber.ShouldBe("ORD-2026-000001");
        result.Status.ShouldBe(OrderStatus.Pendiente);
        result.PaymentStatus.ShouldBe(PaymentStatus.SinPago);
        result.ClientName.ShouldBe("Ana López");
        result.ClientPhone.ShouldBe("8888-0000");
        result.DeliveryAddress.ShouldBe("Casa #1, Managua");
        result.RegisteredAt.ShouldBe(Now);
        result.CreatedBy.ShouldBe(_currentUser.UserId);
        result.Total.ShouldBe(300m);
        result.PendingBalance.ShouldBe(300m);
        result.Excess.ShouldBe(0m);
        result.Lines.Count.ShouldBe(1);
        result.Lines[0].UnitPrice.ShouldBe(150m);
        result.Lines[0].Subtotal.ShouldBe(300m);

        _orders.Items.Single().RowVersion.ShouldBe(0);
        _unitOfWork.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task CreateOrder_with_inactive_product_is_rejected_by_the_domain()
    {
        var (clientId, productId) = await SeedAsync(activeProduct: false);

        var exception = await Should.ThrowAsync<OrderRuleException>(
            () => NewCreateHandler().Handle(Command(clientId, productId), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("product.inactive");
        _orders.Items.ShouldBeEmpty();
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateOrder_with_inactive_client_is_rejected_by_the_domain()
    {
        var (clientId, productId) = await SeedAsync(activeClient: false);

        var exception = await Should.ThrowAsync<OrderRuleException>(
            () => NewCreateHandler().Handle(Command(clientId, productId), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("client.inactive");
        _orders.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateOrder_with_unknown_product_throws_not_found()
    {
        var (clientId, _) = await SeedAsync();

        var exception = await Should.ThrowAsync<NotFoundException>(
            () => NewCreateHandler().Handle(Command(clientId, Guid.NewGuid()), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("product.not_found");
        _orders.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateOrder_with_unknown_client_throws_not_found()
    {
        var (_, productId) = await SeedAsync();

        var exception = await Should.ThrowAsync<NotFoundException>(
            () => NewCreateHandler().Handle(Command(Guid.NewGuid(), productId), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("client.not_found");
    }

    [Fact]
    public async Task CreateOrder_with_empty_lines_is_a_domain_rule_and_null_lines_an_input_error()
    {
        var (clientId, _) = await SeedAsync();

        var domainException = await Should.ThrowAsync<DomainValidationException>(
            () => NewCreateHandler().Handle(
                new CreateOrderCommand(clientId, "Dirección", null, []),
                TestContext.Current.CancellationToken).AsTask());
        domainException.Code.ShouldBe("order.at_least_one_line");

        var validationException = await Should.ThrowAsync<ValidationException>(
            () => NewCreateHandler().Handle(
                new CreateOrderCommand(clientId, "Dirección", null, null!),
                TestContext.Current.CancellationToken).AsTask());
        validationException.Errors.ShouldContain(error => error.Code == "order.lines_required");
    }

    [Fact]
    public async Task CreateOrder_rejects_empty_client_id_before_touching_the_domain()
    {
        var (_, productId) = await SeedAsync();

        var exception = await Should.ThrowAsync<ValidationException>(
            () => NewCreateHandler().Handle(Command(Guid.Empty, productId), TestContext.Current.CancellationToken).AsTask());

        exception.Errors.ShouldContain(error => error.Code == "client.id_required");
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task GetOrderById_returns_detail_with_financial_position()
    {
        var order = await SeedOrderAsync(unitPrice: 100m, quantity: 3);
        await _payments.AddAsync(
            Payment.Create(order.Id, Money.From(50m), PaymentMethod.Efectivo, Now, null, _currentUser.UserId),
            TestContext.Current.CancellationToken);

        var handler = new GetOrderByIdHandler(_orders, _payments);
        var result = await handler.Handle(new GetOrderByIdQuery(order.Id), TestContext.Current.CancellationToken);

        result.Total.ShouldBe(300m);
        result.ActivePayments.ShouldBe(50m);
        result.Refunds.ShouldBe(0m);
        result.PendingBalance.ShouldBe(250m);
        result.Excess.ShouldBe(0m);
        result.StatusHistory.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetOrderById_unknown_throws_not_found()
    {
        var handler = new GetOrderByIdHandler(_orders, _payments);

        var exception = await Should.ThrowAsync<NotFoundException>(
            () => handler.Handle(new GetOrderByIdQuery(Guid.NewGuid()), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("order.not_found");
    }

    [Fact]
    public async Task GetOrderByNumber_parses_the_visible_number()
    {
        var order = await SeedOrderAsync();

        var handler = new GetOrderByNumberHandler(_orders, _payments);
        var result = await handler.Handle(new GetOrderByNumberQuery("ORD-2026-000001"), TestContext.Current.CancellationToken);

        result.OrderId.ShouldBe(order.Id);

        var invalidFormat = await Should.ThrowAsync<DomainValidationException>(
            () => handler.Handle(new GetOrderByNumberQuery("OTRO-1"), TestContext.Current.CancellationToken).AsTask());
        invalidFormat.Code.ShouldBe("order.number_invalid");

        var unknown = await Should.ThrowAsync<NotFoundException>(
            () => handler.Handle(new GetOrderByNumberQuery("ORD-2026-999999"), TestContext.Current.CancellationToken).AsTask());
        unknown.Code.ShouldBe("order.not_found");
    }

    [Fact]
    public async Task ListOrders_filters_by_status_and_registered_range()
    {
        var (clientId, productId) = await SeedAsync();
        var create = NewCreateHandler();
        await create.Handle(Command(clientId, productId), TestContext.Current.CancellationToken);

        var second = await create.Handle(Command(clientId, productId), TestContext.Current.CancellationToken);
        var cancel = new CancelOrderHandler(_orders, _payments, _clock, _currentUser, _unitOfWork);
        await cancel.Handle(new CancelOrderCommand(second.OrderId, "Cliente se arrepintió"), TestContext.Current.CancellationToken);

        var handler = new ListOrdersHandler(_orders);

        var pending = await handler.Handle(new ListOrdersQuery(Status: OrderStatus.Pendiente), TestContext.Current.CancellationToken);
        pending.TotalCount.ShouldBe(1);

        var canceled = await handler.Handle(new ListOrdersQuery(Status: OrderStatus.Cancelado), TestContext.Current.CancellationToken);
        canceled.TotalCount.ShouldBe(1);

        var inRange = await handler.Handle(
            new ListOrdersQuery(
                From: new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero),
                To: new DateTimeOffset(2026, 12, 6, 0, 0, 0, TimeSpan.Zero)),
            TestContext.Current.CancellationToken);
        inRange.TotalCount.ShouldBe(2);

        var outsideRange = await handler.Handle(
            new ListOrdersQuery(
                From: new DateTimeOffset(2026, 12, 6, 0, 0, 0, TimeSpan.Zero),
                To: new DateTimeOffset(2026, 12, 7, 0, 0, 0, TimeSpan.Zero)),
            TestContext.Current.CancellationToken);
        outsideRange.TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task ListOrders_rejects_invalid_range()
    {
        var handler = new ListOrdersHandler(_orders);

        var exception = await Should.ThrowAsync<ValidationException>(
            () => handler.Handle(
                new ListOrdersQuery(
                    From: new DateTimeOffset(2026, 12, 6, 0, 0, 0, TimeSpan.Zero),
                    To: new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero)),
                TestContext.Current.CancellationToken).AsTask());

        exception.Errors.ShouldContain(error => error.Code == "filter.range_invalid");
    }

    [Fact]
    public async Task ChangeStatus_moves_the_order_and_records_history()
    {
        var order = await SeedOrderAsync();
        var handler = new ChangeOrderStatusHandler(_orders, _payments, _clock, _currentUser, _unitOfWork);

        var result = await handler.Handle(new ChangeOrderStatusCommand(order.Id, OrderStatus.Confirmado, null), TestContext.Current.CancellationToken);

        result.Status.ShouldBe(OrderStatus.Confirmado);
        result.StatusHistory.Count.ShouldBe(1);
        result.StatusHistory[0].FromStatus.ShouldBe(OrderStatus.Pendiente);
        result.StatusHistory[0].ToStatus.ShouldBe(OrderStatus.Confirmado);
        result.StatusHistory[0].ChangedAt.ShouldBe(Now);
        result.StatusHistory[0].ChangedBy.ShouldBe(_currentUser.UserId);
        order.RowVersion.ShouldBe(1);
        _unitOfWork.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task ChangeStatus_with_invalid_transition_propagates_and_does_not_save()
    {
        var order = await SeedOrderAsync();
        var handler = new ChangeOrderStatusHandler(_orders, _payments, _clock, _currentUser, _unitOfWork);

        var exception = await Should.ThrowAsync<InvalidOrderTransitionException>(
            () => handler.Handle(new ChangeOrderStatusCommand(order.Id, OrderStatus.EnReparto, null), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("order.invalid_transition");
        order.Status.ShouldBe(OrderStatus.Pendiente);
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Cancel_requires_a_reason_and_keeps_the_financial_data()
    {
        var order = await SeedOrderAsync(unitPrice: 100m, quantity: 3);
        var handler = new CancelOrderHandler(_orders, _payments, _clock, _currentUser, _unitOfWork);

        var missingReason = await Should.ThrowAsync<DomainValidationException>(
            () => handler.Handle(new CancelOrderCommand(order.Id, "  "), TestContext.Current.CancellationToken).AsTask());
        missingReason.Code.ShouldBe("order.cancel_reason_required");

        var result = await handler.Handle(new CancelOrderCommand(order.Id, "Fuera de zona"), TestContext.Current.CancellationToken);

        result.Status.ShouldBe(OrderStatus.Cancelado);
        result.Total.ShouldBe(300m);
        result.Lines.Count.ShouldBe(1);
        result.StatusHistory.Single().Reason.ShouldBe("Fuera de zona");
        _unitOfWork.SaveCount.ShouldBe(1);
    }

    private async Task<Order> SeedOrderAsync(decimal unitPrice = 150m, int quantity = 2)
    {
        var client = Client.Create("Ana López", "8888-0000", "Casa #1");
        var product = Product.Create("Pollo asado", unitPrice);

        var order = Order.Create(
            OrderNumber.ForSequence(2026, _orders.Items.Count + 1),
            client,
            "Casa #1, Managua",
            Now,
            null,
            _currentUser.UserId,
            [new OrderLineInput(product, quantity)]);

        await _orders.AddAsync(order);
        return order;
    }
}
