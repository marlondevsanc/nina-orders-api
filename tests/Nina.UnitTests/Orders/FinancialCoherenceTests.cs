using Nina.Domain.Clients;
using Nina.Domain.Common;
using Nina.Domain.Orders;
using Nina.Domain.Payments;
using Nina.Domain.Products;
using Shouldly;

namespace Nina.UnitTests.Orders;

/// <summary>
/// Coherencia financiera entre pedidos con total C$0, pagos parciales/completos,
/// sobrepagos, devoluciones, anulaciones y cancelaciones (FASE 3.1, §5 del informe).
/// Los importes activos/devoluciones se derivan aquí igual que lo hará Application
/// (solo pagos no anulados; devoluciones acumuladas), sin infraestructura.
/// </summary>
public class FinancialCoherenceTests
{
    private static readonly Guid OperatorId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid AdminId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly DateTimeOffset At =
        new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    private static Order NewOrderOf(Money unitPrice, int quantity = 1) =>
        Order.Create(
            OrderNumber.ForSequence(2026, 1),
            Client.Create("Ana López", "8888-0000"),
            "Casa #1, Managua",
            At,
            null,
            OperatorId,
            [new OrderLineInput(Product.Create("Pollo asado", unitPrice), quantity)]);

    private static Money ActivePayments(IReadOnlyCollection<Payment> payments) =>
        payments.Aggregate(Money.Zero, (sum, payment) => payment.IsVoided ? sum : sum + payment.Amount);

    private static Money RefundsTotal(IReadOnlyCollection<Payment> payments) =>
        payments.Aggregate(Money.Zero, (sum, payment) => sum + payment.RefundedTotal);

    private static Payment Pay(Order order, List<Payment> payments, Money amount, PaymentMethod method = PaymentMethod.Efectivo)
    {
        order.EnsureCanRegisterPayment(amount, ActivePayments(payments), RefundsTotal(payments));

        var payment = Payment.Create(order.Id, amount, method, At, null, OperatorId);
        payments.Add(payment);
        return payment;
    }

    private static void Sync(Order order, IReadOnlyCollection<Payment> payments) =>
        order.ApplyFinancialUpdate(ActivePayments(payments), RefundsTotal(payments));

    [Fact]
    public void Full_flow_partial_payments_refund_overpayment_and_void_stay_consistent()
    {
        var order = NewOrderOf(500m, 2); // total C$ 1,000.00
        var payments = new List<Payment>();

        var first = Pay(order, payments, 600m);
        Sync(order, payments);
        order.PaymentStatus.ShouldBe(PaymentStatus.Parcial);
        order.GetSaldoPendiente(ActivePayments(payments), RefundsTotal(payments)).Amount.ShouldBe(400.00m);

        Pay(order, payments, 400m, PaymentMethod.Transferencia);
        Sync(order, payments);
        order.PaymentStatus.ShouldBe(PaymentStatus.Pagado);
        order.GetSaldoPendiente(ActivePayments(payments), RefundsTotal(payments)).IsZero.ShouldBeTrue();

        first.RegisterRefund(200m, At, "Producto parcialmente dañado", AdminId);
        Sync(order, payments);
        order.PaymentStatus.ShouldBe(PaymentStatus.Parcial);
        order.GetSaldoPendiente(ActivePayments(payments), RefundsTotal(payments)).Amount.ShouldBe(200.00m);
        order.GetExcedente(ActivePayments(payments), RefundsTotal(payments)).IsZero.ShouldBeTrue();

        // D-04: se acepta un pago que cubre el saldo y produce excedente.
        Pay(order, payments, 300m);
        Sync(order, payments);
        order.PaymentStatus.ShouldBe(PaymentStatus.Excedente);
        order.GetExcedente(ActivePayments(payments), RefundsTotal(payments)).Amount.ShouldBe(100.00m);
        order.GetSaldoPendiente(ActivePayments(payments), RefundsTotal(payments)).IsZero.ShouldBeTrue();

        // La anulación excluye el monto de los pagos activos y recalcula todo.
        var voided = payments.Single(p => p.Method == PaymentMethod.Transferencia);
        voided.Void(At, AdminId, "Pago duplicado");
        Sync(order, payments);

        order.PaymentStatus.ShouldBe(PaymentStatus.Parcial);
        order.GetExcedente(ActivePayments(payments), RefundsTotal(payments)).IsZero.ShouldBeTrue();
        order.GetSaldoPendiente(ActivePayments(payments), RefundsTotal(payments)).Amount.ShouldBe(300.00m);

        // Los registros siguen siendo independientes y auditables.
        payments.Count.ShouldBe(3);
        voided.IsVoided.ShouldBeTrue();
        voided.VoidedBy.ShouldBe(AdminId);
        voided.VoidedAt.ShouldBe(At);
        voided.Amount.Amount.ShouldBe(400.00m);
        first.Refunds.Count.ShouldBe(1);
        first.Amount.Amount.ShouldBe(600.00m);
    }

    [Fact]
    public void Voided_payments_are_not_counted_as_active_payments()
    {
        var order = NewOrderOf(1000m);
        var payments = new List<Payment>();
        var payment = Pay(order, payments, 1000m);

        Sync(order, payments);
        order.PaymentStatus.ShouldBe(PaymentStatus.Pagado);

        payment.Void(At, AdminId, "Registrado por error");
        Sync(order, payments);

        ActivePayments(payments).IsZero.ShouldBeTrue();
        order.PaymentStatus.ShouldBe(PaymentStatus.SinPago);
        order.GetSaldoPendiente(ActivePayments(payments), RefundsTotal(payments)).Amount.ShouldBe(1000.00m);
        order.RowVersion.ShouldBe(2);
        payment.Amount.Amount.ShouldBe(1000.00m);
    }

    [Fact]
    public void Refunds_never_exceed_the_original_payment_amount()
    {
        var order = NewOrderOf(500m, 2);
        var payments = new List<Payment>();

        var small = Payment.Create(order.Id, 300m, PaymentMethod.Efectivo, At, null, OperatorId);
        var big = Payment.Create(order.Id, 700m, PaymentMethod.Transferencia, At, null, OperatorId);
        payments.Add(small);
        payments.Add(big);

        small.RegisterRefund(300m, At, "Devolución total del pago pequeño", AdminId);
        Should.Throw<RefundRuleException>(() => small.RegisterRefund(1m, At, "Ya no queda importe", AdminId));

        big.RegisterRefund(500m, At, "Devolución parcial", AdminId);
        big.RegisterRefund(200m, At, "Devolución del resto", AdminId);
        Should.Throw<RefundRuleException>(() => big.RegisterRefund(0.01m, At, "Excede el pago", AdminId));

        small.RefundedTotal.Amount.ShouldBe(300.00m);
        big.RefundedTotal.Amount.ShouldBe(700.00m);

        Sync(order, payments);
        order.PaymentStatus.ShouldBe(PaymentStatus.SinPago);
        order.GetSaldoPendiente(ActivePayments(payments), RefundsTotal(payments)).Amount.ShouldBe(1000.00m);
    }

    [Fact]
    public void Canceling_an_order_keeps_payments_and_refunds_intact()
    {
        var order = NewOrderOf(1000m);
        var payments = new List<Payment>();
        var payment = Pay(order, payments, 800m);
        payment.RegisterRefund(100m, At, "Ajuste acordado", AdminId);
        Sync(order, payments);

        order.Cancel(At, AdminId, "El cliente canceló por fuerza mayor");

        order.Status.ShouldBe(OrderStatus.Cancelado);
        payments.Count.ShouldBe(1);
        payment.Refunds.Count.ShouldBe(1);
        payment.Amount.Amount.ShouldBe(800.00m);
        payment.IsVoided.ShouldBeFalse();
        order.Lines.Count.ShouldBe(1);
        order.Total.Amount.ShouldBe(1000.00m);
        order.StatusHistory.Single().Reason.ShouldBe("El cliente canceló por fuerza mayor");

        // El pedido cancelado sigue calculando su estado para auditoría (§18.7).
        order.PaymentStatus.ShouldBe(PaymentStatus.Parcial);
        order.GetSaldoPendiente(ActivePayments(payments), RefundsTotal(payments)).Amount.ShouldBe(300.00m);

        // …pero no admite pagos nuevos.
        Should.Throw<OrderRuleException>(() =>
            order.EnsureCanRegisterPayment(100m, ActivePayments(payments), RefundsTotal(payments)));
    }

    [Fact]
    public void Zero_total_order_has_no_pending_balance_and_no_fictitious_payment()
    {
        var order = NewOrderOf(0m);
        var payments = new List<Payment>();

        order.PaymentStatus.ShouldBe(PaymentStatus.Pagado);
        Sync(order, payments);

        order.PaymentStatus.ShouldBe(PaymentStatus.Pagado);
        order.GetSaldoPendiente(Money.Zero, Money.Zero).IsZero.ShouldBeTrue();
        order.GetExcedente(Money.Zero, Money.Zero).IsZero.ShouldBeTrue();
        payments.ShouldBeEmpty();
        order.Lines.Count.ShouldBe(1);
        order.Lines[0].Subtotal.IsZero.ShouldBeTrue();
        order.Total.IsZero.ShouldBeTrue();
    }

    [Fact]
    public void Pending_balance_is_never_negative_even_with_oversized_payments()
    {
        var order = NewOrderOf(250m, 2); // total C$ 500.00
        var payments = new List<Payment>();

        Pay(order, payments, 900m);
        Sync(order, payments);

        order.PaymentStatus.ShouldBe(PaymentStatus.Excedente);
        order.GetExcedente(ActivePayments(payments), RefundsTotal(payments)).Amount.ShouldBe(400.00m);
        order.GetSaldoPendiente(ActivePayments(payments), RefundsTotal(payments)).IsZero.ShouldBeTrue();
    }
}
