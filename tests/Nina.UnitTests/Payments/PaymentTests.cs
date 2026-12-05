using Nina.Domain.Common;
using Nina.Domain.Orders;
using Nina.Domain.Payments;
using Shouldly;

namespace Nina.UnitTests.Payments;

public class PaymentTests
{
    private static readonly Guid OrderId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static readonly Guid OperatorId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly DateTimeOffset PaidAt =
        new(2026, 12, 5, 14, 0, 0, TimeSpan.Zero);

    private static Payment NewPayment(Money? amount = null, string? reference = "REF-001") =>
        Payment.Create(OrderId, amount ?? 500m, PaymentMethod.Efectivo, PaidAt, reference, OperatorId);

    [Fact]
    public void Create_sets_fields_and_starts_active()
    {
        var payment = NewPayment(750.5m);

        payment.Id.ShouldNotBe(Guid.Empty);
        payment.OrderId.ShouldBe(OrderId);
        payment.Amount.Amount.ShouldBe(750.50m);
        payment.Method.ShouldBe(PaymentMethod.Efectivo);
        payment.PaidAt.ShouldBe(PaidAt);
        payment.IsVoided.ShouldBeFalse();
        payment.Reference.ShouldBe("REF-001");
        payment.VoidReason.ShouldBeNull();
        payment.RefundedTotal.IsZero.ShouldBeTrue();
        payment.Refunds.ShouldBeEmpty();
        payment.CreatedBy.ShouldBe(OperatorId);
        payment.RowVersion.ShouldBe(0);
    }

    [Fact]
    public void Create_with_blank_reference_stores_null()
    {
        NewPayment(reference: "   ").Reference.ShouldBeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void Create_rejects_non_positive_amount(decimal amount)
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            NewPayment(amount);
        });

        exception.Code.ShouldBe("payment.amount_not_positive");
    }

    [Fact]
    public void Create_rejects_empty_order_id()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            Payment.Create(Guid.Empty, 100m, PaymentMethod.Tarjeta, PaidAt, null, OperatorId);
        });

        exception.Code.ShouldBe("payment.order_id_required");
    }

    [Fact]
    public void Create_rejects_undefined_payment_method()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            Payment.Create(OrderId, 100m, (PaymentMethod)99, PaidAt, null, OperatorId);
        });

        exception.Code.ShouldBe("payment.method_invalid");
    }

    [Fact]
    public void Create_rejects_empty_created_by()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            Payment.Create(OrderId, 100m, PaymentMethod.Transferencia, PaidAt, null, Guid.Empty);
        });

        exception.Code.ShouldBe("payment.created_by_required");
    }

    [Fact]
    public void Create_supports_distinct_methods_per_payment_of_the_same_order()
    {
        var cash = NewPayment(300m);
        var transfer = Payment.Create(OrderId, 700m, PaymentMethod.Transferencia, PaidAt, null, OperatorId);

        cash.OrderId.ShouldBe(transfer.OrderId);
        cash.Method.ShouldBe(PaymentMethod.Efectivo);
        transfer.Method.ShouldBe(PaymentMethod.Transferencia);
        cash.Id.ShouldNotBe(transfer.Id);
    }

    [Fact]
    public void Void_marks_the_payment_and_keeps_the_row_for_audit()
    {
        var payment = NewPayment();

        payment.Void("Monto capturado dos veces");

        payment.IsVoided.ShouldBeTrue();
        payment.VoidReason.ShouldBe("Monto capturado dos veces");
        payment.Amount.Amount.ShouldBe(500.00m);
        payment.RefundedTotal.IsZero.ShouldBeTrue();
        payment.RowVersion.ShouldBe(1);
    }

    [Fact]
    public void Void_twice_throws()
    {
        var payment = NewPayment();
        payment.Void("Motivo");

        var exception = Should.Throw<PaymentRuleException>(() =>
        {
            payment.Void("Otro motivo");
        });

        exception.Code.ShouldBe("payment.already_voided");
        payment.VoidReason.ShouldBe("Motivo");
    }

    [Fact]
    public void Void_without_reason_throws()
    {
        var payment = NewPayment();

        var exception = Should.Throw<DomainValidationException>(() =>
        {
            payment.Void("   ");
        });

        exception.Code.ShouldBe("payment.void_reason_required");
        payment.IsVoided.ShouldBeFalse();
    }

    [Fact]
    public void Void_payment_with_refunds_is_rejected()
    {
        var payment = NewPayment(100m);
        payment.RegisterRefund(40m, PaidAt, "Producto equivocado", OperatorId);

        var exception = Should.Throw<PaymentRuleException>(() =>
        {
            payment.Void("Motivo");
        });

        exception.Code.ShouldBe("payment.has_refunds");
        payment.IsVoided.ShouldBeFalse();
    }

    [Fact]
    public void Void_after_full_refund_is_also_rejected()
    {
        var payment = NewPayment(100m);
        payment.RegisterRefund(100m, PaidAt, "Devolución total", OperatorId);

        var exception = Should.Throw<PaymentRuleException>(() =>
        {
            payment.Void("Motivo");
        });

        exception.Code.ShouldBe("payment.has_refunds");
    }
}
