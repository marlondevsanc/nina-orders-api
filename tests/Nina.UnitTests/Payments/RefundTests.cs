using Nina.Domain.Clients;
using Nina.Domain.Common;
using Nina.Domain.Orders;
using Nina.Domain.Payments;
using Nina.Domain.Products;
using Shouldly;

namespace Nina.UnitTests.Payments;

public class RefundTests
{
    private static readonly Guid OrderId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static readonly Guid OperatorId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid AdminId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly DateTimeOffset PaidAt =
        new(2026, 12, 5, 14, 0, 0, TimeSpan.Zero);

    private static Payment NewPayment(Money? amount = null) =>
        Payment.Create(OrderId, amount ?? 100m, PaymentMethod.Efectivo, PaidAt, null, OperatorId);

    [Fact]
    public void RegisterRefund_creates_the_row_and_updates_totals()
    {
        var payment = NewPayment(100m);

        var refund = payment.RegisterRefund(60m, PaidAt, "Cliente devolvió parte", AdminId);

        refund.Id.ShouldNotBe(Guid.Empty);
        refund.PaymentId.ShouldBe(payment.Id);
        refund.Amount.Amount.ShouldBe(60.00m);
        refund.RefundedAt.ShouldBe(PaidAt);
        refund.Reason.ShouldBe("Cliente devolvió parte");
        refund.CreatedBy.ShouldBe(AdminId);

        payment.RefundedTotal.Amount.ShouldBe(60.00m);
        payment.Refunds.Count.ShouldBe(1);
        payment.RowVersion.ShouldBe(1);
    }

    [Fact]
    public void Multiple_refunds_accumulate_up_to_the_payment_amount()
    {
        var payment = NewPayment(100m);

        payment.RegisterRefund(60m, PaidAt, "Parcial 1", AdminId);
        payment.RegisterRefund(40m, PaidAt, "Parcial 2", AdminId);

        payment.RefundedTotal.Amount.ShouldBe(100.00m);
        payment.Refunds.Count.ShouldBe(2);
        payment.RowVersion.ShouldBe(2);
    }

    [Fact]
    public void Refund_above_the_remaining_payable_amount_throws()
    {
        var payment = NewPayment(100m);
        payment.RegisterRefund(60m, PaidAt, "Parcial", AdminId);

        var exception = Should.Throw<RefundRuleException>(() =>
        {
            payment.RegisterRefund(40.01m, PaidAt, "Excede", AdminId);
        });

        exception.Code.ShouldBe("refund.exceeds_payment_amount");
        payment.RefundedTotal.Amount.ShouldBe(60.00m);
        payment.Refunds.Count.ShouldBe(1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void RegisterRefund_rejects_non_positive_amount(decimal amount)
    {
        var payment = NewPayment();

        var exception = Should.Throw<DomainValidationException>(() =>
        {
            payment.RegisterRefund(amount, PaidAt, "Motivo", AdminId);
        });

        exception.Code.ShouldBe("refund.amount_not_positive");
        payment.RefundedTotal.IsZero.ShouldBeTrue();
    }

    [Fact]
    public void RegisterRefund_requires_a_reason()
    {
        var payment = NewPayment();

        var exception = Should.Throw<DomainValidationException>(() =>
        {
            payment.RegisterRefund(10m, PaidAt, "  ", AdminId);
        });

        exception.Code.ShouldBe("refund.reason_required");
        payment.Refunds.ShouldBeEmpty();
    }

    [Fact]
    public void RegisterRefund_rejects_empty_created_by()
    {
        var payment = NewPayment();

        var exception = Should.Throw<DomainValidationException>(() =>
        {
            payment.RegisterRefund(10m, PaidAt, "Motivo", Guid.Empty);
        });

        exception.Code.ShouldBe("refund.created_by_required");
    }

    [Fact]
    public void Refund_on_voided_payment_is_rejected()
    {
        var payment = NewPayment();
        payment.Void("Registro incorrecto");

        var exception = Should.Throw<RefundRuleException>(() =>
        {
            payment.RegisterRefund(10m, PaidAt, "Motivo", AdminId);
        });

        exception.Code.ShouldBe("refund.on_voided_payment");
    }

    [Fact]
    public void Refund_on_payment_of_canceled_order_is_allowed()
    {
        var order = CreateOrder();
        var payment = NewPayment(300m);
        order.Cancel(PaidAt, AdminId, "Cliente canceló");

        Should.NotThrow(() =>
        {
            payment.RegisterRefund(300m, PaidAt, "Pedido cancelado: se devuelve el dinero", AdminId);
        });

        payment.RefundedTotal.Amount.ShouldBe(300.00m);
        order.Status.ShouldBe(OrderStatus.Cancelado);
    }

    [Fact]
    public void Void_on_payment_of_canceled_order_is_allowed_as_corrective_action()
    {
        var order = CreateOrder();
        var payment = NewPayment(300m);
        order.Cancel(PaidAt, AdminId, "Cliente canceló");

        Should.NotThrow(() => payment.Void("Pago registrado por error"));

        payment.IsVoided.ShouldBeTrue();
    }

    [Fact]
    public void Refund_row_is_independent_per_registration()
    {
        var payment = NewPayment(100m);

        var first = payment.RegisterRefund(30m, PaidAt, "Primera", AdminId);
        var second = payment.RegisterRefund(20m, PaidAt, "Segunda", AdminId);

        first.Id.ShouldNotBe(second.Id);
        first.Amount.Amount.ShouldBe(30.00m);
        second.Amount.Amount.ShouldBe(20.00m);
        payment.RefundedTotal.Amount.ShouldBe(50.00m);
    }

    private static Order CreateOrder() =>
        Order.Create(
            OrderNumber.ForSequence(2026, 1),
            Client.Create("Ana López", "8888-0000"),
            "Casa #1, Managua",
            PaidAt,
            null,
            OperatorId,
            [new OrderLineInput(Product.Create("Pollo asado", 300m), 1)]);
}
