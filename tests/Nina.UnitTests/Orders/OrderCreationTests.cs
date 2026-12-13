using Nina.Domain.Clients;
using Nina.Domain.Common;
using Nina.Domain.Orders;
using Nina.Domain.Products;
using Shouldly;

namespace Nina.UnitTests.Orders;

public class OrderCreationTests
{
    private static readonly Guid OperatorId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly DateTimeOffset RegisteredAt =
        new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset ScheduledDeliveryAt =
        new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);

    private static Client NewClient(string name = "Ana López", string phone = "8888-0000") =>
        Client.Create(name, phone, "Casa #1, Managua");

    private static Product NewProduct(string name = "Pollo asado", decimal price = 150m) =>
        Product.Create(name, price);

    private static Order CreateOrder(
        Client? client = null,
        OrderLineInput[]? lines = null,
        string deliveryAddress = "Casa #1, Managua",
        OrderNumber? orderNumber = null,
        Guid? createdBy = null) =>
        Order.Create(
            orderNumber ?? OrderNumber.ForSequence(2026, 1),
            client ?? NewClient(),
            deliveryAddress,
            RegisteredAt,
            ScheduledDeliveryAt,
            createdBy ?? OperatorId,
            lines ?? [new OrderLineInput(NewProduct(), 2)]);

    [Fact]
    public void Create_captures_client_and_delivery_snapshots()
    {
        var client = NewClient();

        var order = CreateOrder(client);

        order.ClientId.ShouldBe(client.Id);
        order.ClientNameSnapshot.ShouldBe("Ana López");
        order.ClientPhoneSnapshot.ShouldBe("8888-0000");
        order.DeliveryAddressSnapshot.ShouldBe("Casa #1, Managua");
    }

    [Fact]
    public void Create_computes_line_subtotals_and_total_on_the_server()
    {
        var rice = NewProduct("Arroz", 200m);
        var juice = NewProduct("Jugo", 45.5m);

        var order = CreateOrder(lines:
        [
            new OrderLineInput(rice, 3),
            new OrderLineInput(juice, 2),
        ]);

        order.Lines.Count.ShouldBe(2);
        order.Lines[0].Subtotal.Amount.ShouldBe(600.00m);
        order.Lines[1].Subtotal.Amount.ShouldBe(91.00m);
        order.Total.Amount.ShouldBe(691.00m);
    }

    [Fact]
    public void Create_snapshots_product_name_price_and_id_per_line()
    {
        var product = NewProduct("Pollo asado", 150m);

        var order = CreateOrder(lines: [new OrderLineInput(product, 2)]);

        var line = order.Lines.Single();
        line.ProductId.ShouldBe(product.Id);
        line.ProductName.ShouldBe("Pollo asado");
        line.UnitPrice.Amount.ShouldBe(150.00m);
        line.Quantity.ShouldBe(2);
        line.Subtotal.Amount.ShouldBe(300.00m);
        line.OrderId.ShouldBe(order.Id);
    }

    [Fact]
    public void Create_starts_pendiente_sin_pago_with_zero_row_version_and_no_history()
    {
        var order = CreateOrder();

        order.Id.ShouldNotBe(Guid.Empty);
        order.Status.ShouldBe(OrderStatus.Pendiente);
        order.PaymentStatus.ShouldBe(PaymentStatus.SinPago);
        order.RowVersion.ShouldBe(0);
        order.StatusHistory.ShouldBeEmpty();
        order.CreatedBy.ShouldBe(OperatorId);
        order.RegisteredAt.ShouldBe(RegisteredAt);
        order.ScheduledDeliveryAt.ShouldBe(ScheduledDeliveryAt);
    }

    [Fact]
    public void Create_preserves_the_order_number()
    {
        var order = CreateOrder(orderNumber: OrderNumber.ForSequence(2026, 42));

        order.OrderNumber.Value.ShouldBe("ORD-2026-000042");
    }

    [Fact]
    public void Create_without_lines_throws()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            CreateOrder(lines: []);
        });

        exception.Code.ShouldBe("order.at_least_one_line");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_with_non_positive_quantity_throws(int quantity)
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            CreateOrder(lines: [new OrderLineInput(NewProduct(), quantity)]);
        });

        exception.Code.ShouldBe("order.line_quantity_invalid");
    }

    [Fact]
    public void Create_with_null_product_in_line_throws()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            CreateOrder(lines: [new OrderLineInput(null!, 1)]);
        });

        exception.Code.ShouldBe("order.line_product_required");
    }

    [Fact]
    public void Create_with_blank_delivery_address_throws()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            CreateOrder(deliveryAddress: "  ");
        });

        exception.Code.ShouldBe("order.delivery_address_required");
    }

    [Fact]
    public void Create_with_inactive_client_throws()
    {
        var client = NewClient();
        client.Deactivate();

        var exception = Should.Throw<OrderRuleException>(() =>
        {
            CreateOrder(client);
        });

        exception.Code.ShouldBe("client.inactive");
    }

    [Fact]
    public void Create_with_inactive_product_throws()
    {
        var product = NewProduct();
        product.Deactivate();

        var exception = Should.Throw<OrderRuleException>(() =>
        {
            CreateOrder(lines: [new OrderLineInput(product, 2)]);
        });

        exception.Code.ShouldBe("product.inactive");
    }

    [Fact]
    public void Create_with_mixed_active_and_inactive_products_rejects_the_whole_order()
    {
        var active = NewProduct("Arroz", 200m);
        var inactive = NewProduct("Jugo", 45.5m);
        inactive.Deactivate();

        var exception = Should.Throw<OrderRuleException>(() =>
        {
            CreateOrder(lines:
            [
                new OrderLineInput(active, 1),
                new OrderLineInput(inactive, 2),
            ]);
        });

        exception.Code.ShouldBe("product.inactive");
    }

    [Fact]
    public void Create_with_inactive_product_still_allows_active_products_on_a_new_order()
    {
        var inactive = NewProduct();
        inactive.Deactivate();

        Should.Throw<OrderRuleException>(() => CreateOrder(lines: [new OrderLineInput(inactive, 1)]));

        var order = CreateOrder(lines: [new OrderLineInput(NewProduct("Arroz", 200m), 1)]);

        order.Lines.Count.ShouldBe(1);
        order.Total.Amount.ShouldBe(200.00m);
    }

    [Fact]
    public void Create_with_null_order_number_throws()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            Order.Create(
                null!,
                NewClient(),
                "Casa #1, Managua",
                RegisteredAt,
                ScheduledDeliveryAt,
                OperatorId,
                [new OrderLineInput(NewProduct(), 2)]);
        });

        exception.Code.ShouldBe("order.number_required");
    }

    [Fact]
    public void Create_with_empty_created_by_throws()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            CreateOrder(createdBy: Guid.Empty);
        });

        exception.Code.ShouldBe("order.created_by_required");
    }

    [Fact]
    public void Create_allows_zero_total_order()
    {
        var order = CreateOrder(lines: [new OrderLineInput(NewProduct("Regalo", 0m), 1)]);

        order.Total.IsZero.ShouldBeTrue();
        order.Lines.Single().Subtotal.IsZero.ShouldBeTrue();
    }

    [Fact]
    public void Zero_total_order_is_financially_Paid_without_any_payment_D18()
    {
        var order = CreateOrder(lines: [new OrderLineInput(NewProduct("Regalo", 0m), 1)]);

        order.PaymentStatus.ShouldBe(PaymentStatus.Pagado);
        order.GetSaldoPendiente(Money.Zero, Money.Zero).IsZero.ShouldBeTrue();
        order.GetExcedente(Money.Zero, Money.Zero).IsZero.ShouldBeTrue();

        order.ApplyFinancialUpdate(Money.Zero, Money.Zero);

        order.PaymentStatus.ShouldBe(PaymentStatus.Pagado);
        order.GetSaldoPendiente(Money.Zero, Money.Zero).IsZero.ShouldBeTrue();
        order.RowVersion.ShouldBe(1);
    }

    [Fact]
    public void Later_product_deactivation_keeps_existing_order_untouched_and_queryable()
    {
        var product = NewProduct("Pollo asado", 150m);
        var order = CreateOrder(lines: [new OrderLineInput(product, 2)]);

        product.Deactivate();

        product.IsActive.ShouldBeFalse();
        order.Lines.Count.ShouldBe(1);
        order.Lines[0].ProductName.ShouldBe("Pollo asado");
        order.Lines[0].UnitPrice.Amount.ShouldBe(150.00m);
        order.Total.Amount.ShouldBe(300.00m);
        order.PaymentStatus.ShouldBe(PaymentStatus.SinPago);

        Should.NotThrow(() => order.GetSaldoPendiente(Money.Zero, Money.Zero));
        order.GetSaldoPendiente(Money.Zero, Money.Zero).Amount.ShouldBe(300.00m);
    }

    [Fact]
    public void Later_client_changes_do_not_modify_existing_snapshots()
    {
        var client = NewClient();
        var order = CreateOrder(client);

        client.Update("Ana María López", "7777-1111", "Barrio Centro");

        order.ClientNameSnapshot.ShouldBe("Ana López");
        order.ClientPhoneSnapshot.ShouldBe("8888-0000");
        order.DeliveryAddressSnapshot.ShouldBe("Casa #1, Managua");
        order.ClientId.ShouldBe(client.Id);
    }

    [Fact]
    public void Later_product_changes_do_not_modify_existing_lines()
    {
        var product = NewProduct("Pollo asado", 150m);
        var order = CreateOrder(lines: [new OrderLineInput(product, 2)]);

        product.Update("Pollo asado especial", 175m);
        product.Deactivate();

        var line = order.Lines.Single();
        line.ProductName.ShouldBe("Pollo asado");
        line.UnitPrice.Amount.ShouldBe(150.00m);
        order.Total.Amount.ShouldBe(300.00m);
    }

    [Fact]
    public void Create_assigns_distinct_ids_to_orders()
    {
        var first = CreateOrder();
        var second = CreateOrder();

        first.Id.ShouldNotBe(second.Id);
    }
}
