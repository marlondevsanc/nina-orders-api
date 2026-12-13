using Nina.Domain.Common;
using Nina.Domain.Orders;
using Nina.Domain.Payments;
using Shouldly;

namespace Nina.UnitTests.Payments;

public class PaymentTests
{
    private static readonly Guid OrderId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static readonly Guid OperatorId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid AdminId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly DateTimeOffset PaidAt =
        new(2026, 12, 5, 14, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset VoidedAt =
        new(2026, 12, 5, 16, 30, 0, TimeSpan.Zero);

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
        payment.VoidedAt.ShouldBeNull();
        payment.VoidedBy.ShouldBeNull();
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
    public void Void_records_full_traceability_and_keeps_the_row_for_audit()
    {
        var payment = NewPayment();

        payment.Void(VoidedAt, AdminId, "Monto capturado dos veces");

        payment.IsVoided.ShouldBeTrue();
        payment.VoidedAt.ShouldBe(VoidedAt);
        payment.VoidedAt!.Value.Offset.ShouldBe(TimeSpan.Zero);
        payment.VoidedBy.ShouldBe(AdminId);
        payment.VoidReason.ShouldBe("Monto capturado dos veces");
        payment.Amount.Amount.ShouldBe(500.00m);
        payment.PaidAt.ShouldBe(PaidAt);
        payment.Method.ShouldBe(PaymentMethod.Efectivo);
        payment.CreatedBy.ShouldBe(OperatorId);
        payment.Reference.ShouldBe("REF-001");
        payment.RefundedTotal.IsZero.ShouldBeTrue();
        payment.Refunds.ShouldBeEmpty();
        payment.RowVersion.ShouldBe(1);
    }

    [Fact]
    public void Void_twice_throws()
    {
        var payment = NewPayment();
        payment.Void(VoidedAt, AdminId, "Motivo");

        var exception = Should.Throw<PaymentRuleException>(() =>
        {
            payment.Void(VoidedAt.AddHours(1), AdminId, "Otro motivo");
        });

        exception.Code.ShouldBe("payment.already_voided");
        payment.VoidReason.ShouldBe("Motivo");
        payment.VoidedAt.ShouldBe(VoidedAt);
        payment.VoidedBy.ShouldBe(AdminId);
        payment.RowVersion.ShouldBe(1);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Void_requires_a_non_empty_reason(string? reason)
    {
        var payment = NewPayment();

        var exception = Should.Throw<DomainValidationException>(() =>
        {
            payment.Void(VoidedAt, AdminId, reason!);
        });

        exception.Code.ShouldBe("payment.void_reason_required");
        payment.IsVoided.ShouldBeFalse();
        payment.VoidedAt.ShouldBeNull();
        payment.VoidedBy.ShouldBeNull();
        payment.RowVersion.ShouldBe(0);
    }

    [Fact]
    public void Void_rejects_empty_user_id()
    {
        var payment = NewPayment();

        var exception = Should.Throw<DomainValidationException>(() =>
        {
            payment.Void(VoidedAt, Guid.Empty, "Motivo");
        });

        exception.Code.ShouldBe("payment.voided_by_required");
        payment.IsVoided.ShouldBeFalse();
        payment.RowVersion.ShouldBe(0);
    }

    [Fact]
    public void Void_rejects_date_that_is_not_utc()
    {
        var payment = NewPayment();
        var localLike = new DateTimeOffset(2026, 12, 5, 10, 30, 0, TimeSpan.FromHours(-6));

        var exception = Should.Throw<DomainValidationException>(() =>
        {
            payment.Void(localLike, AdminId, "Motivo");
        });

        exception.Code.ShouldBe("payment.voided_at_invalid");
        payment.IsVoided.ShouldBeFalse();
        payment.VoidedAt.ShouldBeNull();
        payment.RowVersion.ShouldBe(0);
    }

    [Fact]
    public void Void_rejects_default_date()
    {
        var payment = NewPayment();

        var exception = Should.Throw<DomainValidationException>(() =>
        {
            payment.Void(default, AdminId, "Motivo");
        });

        exception.Code.ShouldBe("payment.voided_at_invalid");
        payment.IsVoided.ShouldBeFalse();
    }

    [Fact]
    public void Void_payment_with_refunds_is_rejected()
    {
        var payment = NewPayment(100m);
        payment.RegisterRefund(40m, PaidAt, "Producto equivocado", AdminId);

        var exception = Should.Throw<PaymentRuleException>(() =>
        {
            payment.Void(VoidedAt, AdminId, "Motivo");
        });

        exception.Code.ShouldBe("payment.has_refunds");
        payment.IsVoided.ShouldBeFalse();
        payment.VoidedAt.ShouldBeNull();
        payment.VoidedBy.ShouldBeNull();
    }

    [Fact]
    public void Void_after_full_refund_is_also_rejected()
    {
        var payment = NewPayment(100m);
        payment.RegisterRefund(100m, PaidAt, "Devolución total", AdminId);

        var exception = Should.Throw<PaymentRuleException>(() =>
        {
            payment.Void(VoidedAt, AdminId, "Motivo");
        });

        exception.Code.ShouldBe("payment.has_refunds");
    }
}
