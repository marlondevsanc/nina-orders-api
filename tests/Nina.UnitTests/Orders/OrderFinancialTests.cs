using Nina.Domain.Clients;
using Nina.Domain.Common;
using Nina.Domain.Orders;
using Nina.Domain.Products;
using Shouldly;

namespace Nina.UnitTests.Orders;

public class OrderFinancialTests
{
    private static readonly Guid OperatorId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly DateTimeOffset Now =
        new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Pedido de total C$ 1,000.00 (2 × 500).</summary>
    private static Order NewOrderOf(decimal unitPrice = 500m, int quantity = 2) =>
        Order.Create(
            OrderNumber.ForSequence(2026, 1),
            Client.Create("Ana López", "8888-0000"),
            "Casa #1, Managua",
            Now,
            null,
            OperatorId,
            [new OrderLineInput(Product.Create("Pollo asado", unitPrice), quantity)]);

    [Fact]
    public void Order_with_no_payments_is_SinPago()
    {
        var order = NewOrderOf();

        order.ApplyFinancialUpdate(Money.Zero, Money.Zero);

        order.PaymentStatus.ShouldBe(PaymentStatus.SinPago);
    }

    [Fact]
    public void Partial_net_charge_is_Parcial()
    {
        var order = NewOrderOf();

        order.ApplyFinancialUpdate(400m, Money.Zero);

        order.PaymentStatus.ShouldBe(PaymentStatus.Parcial);
    }

    [Fact]
    public void Net_charge_equal_to_total_is_Pagado()
    {
        var order = NewOrderOf();

        order.ApplyFinancialUpdate(1000m, Money.Zero);

        order.PaymentStatus.ShouldBe(PaymentStatus.Pagado);
    }

    [Fact]
    public void Net_charge_above_total_is_Excedente()
    {
        var order = NewOrderOf();

        order.ApplyFinancialUpdate(1200m, Money.Zero);

        order.PaymentStatus.ShouldBe(PaymentStatus.Excedente);
    }

    [Fact]
    public void Refunds_reduce_net_charge_and_increase_pending_balance()
    {
        var order = NewOrderOf();

        order.ApplyFinancialUpdate(1000m, 300m);

        order.PaymentStatus.ShouldBe(PaymentStatus.Parcial);
        order.GetSaldoPendiente(1000m, 300m).Amount.ShouldBe(300.00m);
    }

    [Fact]
    public void Zero_total_with_zero_net_charge_is_Pagado_per_ordered_evaluation()
    {
        var freeOrder = NewOrderOf(unitPrice: 0m);

        freeOrder.PaymentStatus.ShouldBe(PaymentStatus.Pagado);

        freeOrder.ApplyFinancialUpdate(Money.Zero, Money.Zero);

        freeOrder.PaymentStatus.ShouldBe(PaymentStatus.Pagado);
        freeOrder.GetSaldoPendiente(Money.Zero, Money.Zero).IsZero.ShouldBeTrue();
    }

    [Fact]
    public void Financial_update_bumps_row_version_even_when_payment_status_is_unchanged()
    {
        var order = NewOrderOf();

        order.ApplyFinancialUpdate(Money.Zero, Money.Zero);
        order.PaymentStatus.ShouldBe(PaymentStatus.SinPago);
        order.RowVersion.ShouldBe(1);

        order.ApplyFinancialUpdate(Money.Zero, Money.Zero);
        order.PaymentStatus.ShouldBe(PaymentStatus.SinPago);
        order.RowVersion.ShouldBe(2);
    }

    [Fact]
    public void Financial_update_rejects_negative_inputs()
    {
        var order = NewOrderOf();

        var exception = Should.Throw<DomainValidationException>(() =>
        {
            order.ApplyFinancialUpdate(-100m, Money.Zero);
        });

        exception.Code.ShouldBe("order.financial_inputs_invalid");
    }

    [Fact]
    public void Financial_update_rejects_refunds_above_active_payments()
    {
        var order = NewOrderOf();

        var exception = Should.Throw<DomainValidationException>(() =>
        {
            order.ApplyFinancialUpdate(300m, 400m);
        });

        exception.Code.ShouldBe("order.financial_inputs_invalid");
    }

    [Fact]
    public void Payment_within_pending_balance_is_allowed()
    {
        var order = NewOrderOf();

        Should.NotThrow(() => order.EnsureCanRegisterPayment(700m, 300m, Money.Zero));
    }

    [Fact]
    public void Payment_above_pending_balance_is_allowed_and_produces_excess_D04()
    {
        var order = NewOrderOf();

        Should.NotThrow(() => order.EnsureCanRegisterPayment(701m, 300m, Money.Zero));
        Should.NotThrow(() => order.EnsureCanRegisterPayment(1200m, Money.Zero, Money.Zero));

        order.ApplyFinancialUpdate(1200m, Money.Zero);

        order.PaymentStatus.ShouldBe(PaymentStatus.Excedente);
        order.GetExcedente(1200m, Money.Zero).Amount.ShouldBe(200.00m);
        order.GetSaldoPendiente(1200m, Money.Zero).IsZero.ShouldBeTrue();
    }

    [Fact]
    public void Exact_remaining_balance_and_overshoot_are_both_accepted()
    {
        var order = NewOrderOf();

        Should.NotThrow(() => order.EnsureCanRegisterPayment(700m, 300m, Money.Zero));
        Should.NotThrow(() => order.EnsureCanRegisterPayment(700.01m, 300m, Money.Zero));
        Should.NotThrow(() => order.EnsureCanRegisterPayment(1000m, Money.Zero, Money.Zero));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Non_positive_payment_amount_is_rejected(decimal amount)
    {
        var order = NewOrderOf();

        var exception = Should.Throw<DomainValidationException>(() =>
        {
            order.EnsureCanRegisterPayment(amount, Money.Zero, Money.Zero);
        });

        exception.Code.ShouldBe("payment.amount_not_positive");
    }

    [Fact]
    public void New_payments_are_rejected_on_canceled_orders()
    {
        var order = NewOrderOf();
        order.Cancel(Now, OperatorId, "Cliente canceló");

        var exception = Should.Throw<OrderRuleException>(() =>
        {
            order.EnsureCanRegisterPayment(100m, Money.Zero, Money.Zero);
        });

        exception.Code.ShouldBe("order.payment_on_canceled");
    }

    [Fact]
    public void Refunds_increase_the_balance_that_can_still_be_collected()
    {
        var order = NewOrderOf();

        order.GetSaldoPendiente(500m, 200m).Amount.ShouldBe(700.00m);
        Should.NotThrow(() => order.EnsureCanRegisterPayment(700m, 500m, 200m));
        Should.NotThrow(() => order.EnsureCanRegisterPayment(700.01m, 500m, 200m));
    }

    [Fact]
    public void Excess_is_recalculated_after_a_refund_D04()
    {
        var order = NewOrderOf();

        order.ApplyFinancialUpdate(1500m, Money.Zero);
        order.PaymentStatus.ShouldBe(PaymentStatus.Excedente);
        order.GetExcedente(1500m, Money.Zero).Amount.ShouldBe(500.00m);
        order.GetSaldoPendiente(1500m, Money.Zero).IsZero.ShouldBeTrue();

        order.ApplyFinancialUpdate(1500m, 400m);
        order.PaymentStatus.ShouldBe(PaymentStatus.Excedente);
        order.GetExcedente(1500m, 400m).Amount.ShouldBe(100.00m);
        order.GetSaldoPendiente(1500m, 400m).IsZero.ShouldBeTrue();

        order.ApplyFinancialUpdate(1500m, 500m);
        order.PaymentStatus.ShouldBe(PaymentStatus.Pagado);
        order.GetExcedente(1500m, 500m).IsZero.ShouldBeTrue();
        order.GetSaldoPendiente(1500m, 500m).IsZero.ShouldBeTrue();
    }

    [Fact]
    public void Refund_can_turn_an_excess_into_a_pending_balance_D04()
    {
        var order = NewOrderOf();

        order.ApplyFinancialUpdate(1200m, Money.Zero);
        order.GetExcedente(1200m, Money.Zero).Amount.ShouldBe(200.00m);

        order.ApplyFinancialUpdate(1200m, 500m);
        order.PaymentStatus.ShouldBe(PaymentStatus.Parcial);
        order.GetExcedente(1200m, 500m).IsZero.ShouldBeTrue();
        order.GetSaldoPendiente(1200m, 500m).Amount.ShouldBe(300.00m);
    }

    [Fact]
    public void Pending_balance_is_never_negative()
    {
        var order = NewOrderOf();

        order.GetSaldoPendiente(1500m, Money.Zero).IsZero.ShouldBeTrue();
    }

    [Fact]
    public void Resolver_computes_net_charge()
    {
        PaymentStatusResolver.ComputeCobroNeto(1000m, 300m).Amount.ShouldBe(700.00m);
        PaymentStatusResolver.ComputeCobroNeto(Money.Zero, Money.Zero).IsZero.ShouldBeTrue();
    }

    [Fact]
    public void Resolver_computes_pending_balance_with_the_unified_formula()
    {
        PaymentStatusResolver.ComputeSaldoPendiente(1000m, 400m, 100m).Amount.ShouldBe(700.00m);
        PaymentStatusResolver.ComputeSaldoPendiente(1000m, 1500m, Money.Zero).IsZero.ShouldBeTrue();
    }

    [Fact]
    public void Resolver_computes_excess_only_when_net_charge_exceeds_total()
    {
        PaymentStatusResolver.ComputeExcedente(1000m, 1250m, Money.Zero).Amount.ShouldBe(250.00m);
        PaymentStatusResolver.ComputeExcedente(1000m, 1000m, Money.Zero).IsZero.ShouldBeTrue();
    }

    [Fact]
    public void Resolver_uses_ordered_evaluation_for_status()
    {
        PaymentStatusResolver.Resolve(1000m, Money.Zero, Money.Zero).ShouldBe(PaymentStatus.SinPago);
        PaymentStatusResolver.Resolve(1000m, 500m, Money.Zero).ShouldBe(PaymentStatus.Parcial);
        PaymentStatusResolver.Resolve(1000m, 1000m, Money.Zero).ShouldBe(PaymentStatus.Pagado);
        PaymentStatusResolver.Resolve(1000m, 1500m, Money.Zero).ShouldBe(PaymentStatus.Excedente);
        PaymentStatusResolver.Resolve(1000m, 1000m, 200m).ShouldBe(PaymentStatus.Parcial);
        PaymentStatusResolver.Resolve(Money.Zero, Money.Zero, Money.Zero).ShouldBe(PaymentStatus.Pagado);
    }

    [Fact]
    public void Negative_totals_are_rejected_D18()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            OrderCalculator.ComputeTotal([100m, -150m]);
        });

        exception.Code.ShouldBe("order.total_negative");

        OrderCalculator.ComputeTotal([100m, -100m]).IsZero.ShouldBeTrue();
        OrderCalculator.ComputeTotal([]).IsZero.ShouldBeTrue();
    }

    [Fact]
    public void Zero_total_order_never_generates_pending_balance_or_requires_a_payment_D18()
    {
        var freeOrder = NewOrderOf(unitPrice: 0m);

        freeOrder.PaymentStatus.ShouldBe(PaymentStatus.Pagado);
        freeOrder.GetSaldoPendiente(Money.Zero, Money.Zero).IsZero.ShouldBeTrue();
        freeOrder.GetExcedente(Money.Zero, Money.Zero).IsZero.ShouldBeTrue();

        Should.NotThrow(() => freeOrder.EnsureCanRegisterPayment(1m, Money.Zero, Money.Zero));

        freeOrder.ApplyFinancialUpdate(1m, Money.Zero);
        freeOrder.PaymentStatus.ShouldBe(PaymentStatus.Excedente);
        freeOrder.GetExcedente(1m, Money.Zero).Amount.ShouldBe(1.00m);
        freeOrder.GetSaldoPendiente(1m, Money.Zero).IsZero.ShouldBeTrue();
    }
}
