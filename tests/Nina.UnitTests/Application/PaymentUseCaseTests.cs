using Nina.Application.Payments.Dtos;
using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Exceptions;
using Nina.Application.Orders.Handlers;
using Nina.Application.Orders.Queries;
using Nina.Application.Payments.Commands;
using Nina.Application.Payments.Handlers;
using Nina.Application.Payments.Queries;
using Nina.Domain.Clients;
using Nina.Domain.Common;
using Nina.Domain.Orders;
using Nina.Domain.Payments;
using Nina.Domain.Products;
using Nina.Domain.Users;
using Nina.UnitTests.Application.Fakes;
using Shouldly;

namespace Nina.UnitTests.Application;

public class PaymentUseCaseTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    private readonly InMemoryOrderRepository _orders = new();
    private readonly InMemoryPaymentRepository _payments = new();
    private readonly FakeClock _clock = new(Now);
    private readonly FakeCurrentUser _currentUser = new(Guid.Parse("22222222-2222-2222-2222-222222222222"));
    private readonly FakeUnitOfWork _unitOfWork = new();

    private RegisterPaymentHandler NewRegisterHandler() =>
        new(_orders, _payments, _clock, _currentUser, _unitOfWork);

    private VoidPaymentHandler NewVoidHandler() =>
        new(_payments, _orders, _clock, _currentUser, _unitOfWork);

    private RegisterRefundHandler NewRefundHandler() =>
        new(_payments, _orders, _clock, _currentUser, _unitOfWork);

    private async Task<Order> SeedOrderAsync(decimal unitPrice = 100m, int quantity = 3)
    {
        var client = Client.Create("Ana López", "8888-0000");
        var product = Product.Create("Pollo asado", unitPrice);

        var order = Order.Create(
            OrderNumber.ForSequence(2026, _orders.Items.Count + 1),
            client,
            "Casa #1",
            Now,
            null,
            _currentUser.UserId,
            [new OrderLineInput(product, quantity)]);

        await _orders.AddAsync(order);
        return order;
    }

    private async Task<PaymentDto> PayAsync(Order order, decimal amount, PaymentMethod method = PaymentMethod.Efectivo) =>
        await NewRegisterHandler().Handle(
            new RegisterPaymentCommand(order.Id, amount, method, "REF-1"),
            TestContext.Current.CancellationToken);

    [Fact]
    public async Task RegisterPayment_updates_the_order_financial_state_in_one_transaction()
    {
        var order = await SeedOrderAsync();

        var result = await PayAsync(order, 100m);

        result.OrderId.ShouldBe(order.Id);
        result.Amount.ShouldBe(100m);
        result.Method.ShouldBe(PaymentMethod.Efectivo);
        result.PaidAt.ShouldBe(Now);
        result.IsVoided.ShouldBeFalse();
        result.RefundedTotal.ShouldBe(0m);

        order.PaymentStatus.ShouldBe(PaymentStatus.Parcial);
        order.RowVersion.ShouldBe(1);
        _unitOfWork.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task RegisterPayment_full_amount_marks_the_order_as_paid()
    {
        var order = await SeedOrderAsync();

        await PayAsync(order, 300m);

        order.PaymentStatus.ShouldBe(PaymentStatus.Pagado);
    }

    [Fact]
    public async Task RegisterPayment_allows_overpayment_and_represents_the_excess()
    {
        var order = await SeedOrderAsync();

        var result = await PayAsync(order, 400m, PaymentMethod.Transferencia);

        result.Amount.ShouldBe(400m);
        order.PaymentStatus.ShouldBe(PaymentStatus.Excedente);
        order.GetExcedente(Money.From(400m), Money.Zero).Amount.ShouldBe(100m);
    }

    [Fact]
    public async Task RegisterPayment_accumulates_multiple_partial_payments()
    {
        var order = await SeedOrderAsync();

        await PayAsync(order, 100m);
        _unitOfWork.SaveCount.ShouldBe(1);
        _unitOfWork.Reset();

        await PayAsync(order, 150m, PaymentMethod.Tarjeta);

        _payments.Items.Count.ShouldBe(2);
        order.PaymentStatus.ShouldBe(PaymentStatus.Parcial);
        order.RowVersion.ShouldBe(2);
        _unitOfWork.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task RegisterPayment_on_canceled_order_is_rejected_by_the_domain()
    {
        var order = await SeedOrderAsync();
        order.Cancel(Now, _currentUser.UserId, "Sin presupuesto");

        var exception = await Should.ThrowAsync<OrderRuleException>(
            () => NewRegisterHandler().Handle(
                new RegisterPaymentCommand(order.Id, 100m, PaymentMethod.Efectivo, null),
                TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("order.payment_on_canceled");
        _payments.Items.ShouldBeEmpty();
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task RegisterPayment_with_zero_amount_is_rejected_by_the_domain()
    {
        var order = await SeedOrderAsync();

        var exception = await Should.ThrowAsync<DomainValidationException>(
            () => NewRegisterHandler().Handle(
                new RegisterPaymentCommand(order.Id, 0m, PaymentMethod.Efectivo, null),
                TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("payment.amount_not_positive");
    }

    [Fact]
    public async Task RegisterPayment_unknown_order_throws_not_found()
    {
        var exception = await Should.ThrowAsync<NotFoundException>(
            () => NewRegisterHandler().Handle(
                new RegisterPaymentCommand(Guid.NewGuid(), 100m, PaymentMethod.Efectivo, null),
                TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("order.not_found");
    }

    [Fact]
    public async Task VoidPayment_keeps_the_row_but_excludes_it_from_the_totals()
    {
        var order = await SeedOrderAsync();
        var payment = await PayAsync(order, 300m);
        order.PaymentStatus.ShouldBe(PaymentStatus.Pagado);
        _unitOfWork.Reset();

        var result = await NewVoidHandler().Handle(new VoidPaymentCommand(payment.PaymentId, "Captura duplicada"), TestContext.Current.CancellationToken);

        result.IsVoided.ShouldBeTrue();
        result.VoidedAt.ShouldBe(Now);
        result.VoidedBy.ShouldBe(_currentUser.UserId);
        result.VoidReason.ShouldBe("Captura duplicada");

        order.PaymentStatus.ShouldBe(PaymentStatus.SinPago);
        order.RowVersion.ShouldBe(2);
        _payments.Items.Single().IsVoided.ShouldBeTrue();
        _unitOfWork.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task VoidPayment_with_refunds_is_rejected_by_the_domain()
    {
        var order = await SeedOrderAsync();
        var payment = await PayAsync(order, 300m);
        await NewRefundHandler().Handle(new RegisterRefundCommand(payment.PaymentId, 50m, "Falta entregado"), TestContext.Current.CancellationToken);
        _unitOfWork.Reset();

        var exception = await Should.ThrowAsync<PaymentRuleException>(
            () => NewVoidHandler().Handle(new VoidPaymentCommand(payment.PaymentId, "Error"), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("payment.has_refunds");
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task VoidPayment_requires_user_date_and_reason()
    {
        var order = await SeedOrderAsync();
        var payment = await PayAsync(order, 300m);

        var exception = await Should.ThrowAsync<DomainValidationException>(
            () => NewVoidHandler().Handle(new VoidPaymentCommand(payment.PaymentId, "  "), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("payment.void_reason_required");
    }

    [Fact]
    public async Task VoidPayment_unknown_throws_not_found()
    {
        var exception = await Should.ThrowAsync<NotFoundException>(
            () => NewVoidHandler().Handle(new VoidPaymentCommand(Guid.NewGuid(), "Motivo"), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("payment.not_found");
    }

    [Fact]
    public async Task RegisterRefund_partial_recalculates_the_order_and_increases_the_balance()
    {
        var order = await SeedOrderAsync();
        var payment = await PayAsync(order, 300m);

        var result = await NewRefundHandler().Handle(
            new RegisterRefundCommand(payment.PaymentId, 50m, "Producto en mal estado"),
            TestContext.Current.CancellationToken);

        result.Amount.ShouldBe(50m);
        result.Reason.ShouldBe("Producto en mal estado");
        result.RefundedAt.ShouldBe(Now);
        order.PaymentStatus.ShouldBe(PaymentStatus.Parcial);
        order.RowVersion.ShouldBe(2);

        var detail = await new GetOrderByIdHandler(_orders, _payments)
            .Handle(new GetOrderByIdQuery(order.Id), TestContext.Current.CancellationToken);
        detail.Refunds.ShouldBe(50m);
        detail.PendingBalance.ShouldBe(50m);
    }

    [Fact]
    public async Task RegisterRefund_cannot_exceed_the_payment_amount()
    {
        var order = await SeedOrderAsync();
        var payment = await PayAsync(order, 300m);
        await NewRefundHandler().Handle(new RegisterRefundCommand(payment.PaymentId, 250m, "Parcial"), TestContext.Current.CancellationToken);

        var exception = await Should.ThrowAsync<RefundRuleException>(
            () => NewRefundHandler().Handle(
                new RegisterRefundCommand(payment.PaymentId, 60m, "Otra vez"),
                TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("refund.exceeds_payment_amount");
    }

    [Fact]
    public async Task RegisterRefund_is_allowed_on_a_canceled_order()
    {
        var order = await SeedOrderAsync();
        var payment = await PayAsync(order, 300m);
        order.Cancel(Now, _currentUser.UserId, "Cliente canceló");

        var result = await NewRefundHandler().Handle(
            new RegisterRefundCommand(payment.PaymentId, 100m, "Pedido cancelado"),
            TestContext.Current.CancellationToken);

        result.Amount.ShouldBe(100m);
        order.Status.ShouldBe(OrderStatus.Cancelado);
        order.PaymentStatus.ShouldBe(PaymentStatus.Parcial);
    }

    [Fact]
    public async Task RegisterRefund_unknown_payment_throws_not_found()
    {
        var exception = await Should.ThrowAsync<NotFoundException>(
            () => NewRefundHandler().Handle(
                new RegisterRefundCommand(Guid.NewGuid(), 10m, "Motivo"),
                TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("payment.not_found");
    }

    [Fact]
    public async Task ListOrderPayments_and_ListPaymentRefunds_return_dtos()
    {
        var order = await SeedOrderAsync();
        var payment = await PayAsync(order, 300m);
        await NewRefundHandler().Handle(new RegisterRefundCommand(payment.PaymentId, 40m, "Falta"), TestContext.Current.CancellationToken);

        var payments = await new ListOrderPaymentsHandler(_payments)
            .Handle(new ListOrderPaymentsQuery(order.Id), TestContext.Current.CancellationToken);
        payments.Count.ShouldBe(1);
        payments.Single().Amount.ShouldBe(300m);

        var refunds = await new ListPaymentRefundsHandler(_payments)
            .Handle(new ListPaymentRefundsQuery(payment.PaymentId), TestContext.Current.CancellationToken);
        refunds.Count.ShouldBe(1);
        refunds.Single().Amount.ShouldBe(40m);

        var missing = await Should.ThrowAsync<NotFoundException>(
            () => new ListPaymentRefundsHandler(_payments)
                .Handle(new ListPaymentRefundsQuery(Guid.NewGuid()), TestContext.Current.CancellationToken).AsTask());
        missing.Code.ShouldBe("payment.not_found");
    }

    [Fact]
    public async Task VoidPayment_as_admin_is_allowed_and_records_the_admin_as_voidedBy()
    {
        var order = await SeedOrderAsync();
        var payment = await PayAsync(order, 300m);
        _unitOfWork.Reset();
        var admin = new FakeCurrentUser(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"));

        var result = await new VoidPaymentHandler(_payments, _orders, _clock, admin, _unitOfWork)
            .Handle(new VoidPaymentCommand(payment.PaymentId, "Captura duplicada"), TestContext.Current.CancellationToken);

        result.IsVoided.ShouldBeTrue();
        result.VoidedBy.ShouldBe(admin.UserId);
        result.VoidedAt.ShouldBe(Now);
        _payments.Items.Single().IsVoided.ShouldBeTrue();
        _unitOfWork.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task VoidPayment_as_operator_is_forbidden()
    {
        var order = await SeedOrderAsync();
        var payment = await PayAsync(order, 300m);
        _unitOfWork.Reset();
        var operatorUser = new FakeCurrentUser(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"))
        {
            Role = UserRole.Operator,
        };

        var exception = await Should.ThrowAsync<AuthorizationException>(
            () => new VoidPaymentHandler(_payments, _orders, _clock, operatorUser, _unitOfWork)
                .Handle(new VoidPaymentCommand(payment.PaymentId, "Motivo"), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.forbidden");
        _payments.Items.Single().IsVoided.ShouldBeFalse();
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task VoidPayment_unauthenticated_is_rejected()
    {
        var order = await SeedOrderAsync();
        var payment = await PayAsync(order, 300m);
        _unitOfWork.Reset();
        var guest = new FakeCurrentUser(Guid.Empty) { IsAuthenticated = false, Role = null };

        var exception = await Should.ThrowAsync<AuthenticationException>(
            () => new VoidPaymentHandler(_payments, _orders, _clock, guest, _unitOfWork)
                .Handle(new VoidPaymentCommand(payment.PaymentId, "Motivo"), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.unauthenticated");
        _payments.Items.Single().IsVoided.ShouldBeFalse();
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task RegisterRefund_as_admin_is_allowed_and_records_the_admin_as_created_by()
    {
        var order = await SeedOrderAsync();
        var payment = await PayAsync(order, 300m);
        _unitOfWork.Reset();
        var admin = new FakeCurrentUser(Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"));

        var result = await new RegisterRefundHandler(_payments, _orders, _clock, admin, _unitOfWork)
            .Handle(new RegisterRefundCommand(payment.PaymentId, 50m, "Producto dañado"), TestContext.Current.CancellationToken);

        result.CreatedBy.ShouldBe(admin.UserId);
        result.Amount.ShouldBe(50m);
        order.PaymentStatus.ShouldBe(PaymentStatus.Parcial);
        _unitOfWork.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task RegisterRefund_as_operator_is_forbidden()
    {
        var order = await SeedOrderAsync();
        var payment = await PayAsync(order, 300m);
        _unitOfWork.Reset();
        var operatorUser = new FakeCurrentUser(Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"))
        {
            Role = UserRole.Operator,
        };

        var exception = await Should.ThrowAsync<AuthorizationException>(
            () => new RegisterRefundHandler(_payments, _orders, _clock, operatorUser, _unitOfWork)
                .Handle(new RegisterRefundCommand(payment.PaymentId, 50m, "Motivo"), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.forbidden");
        _payments.Items.Single().RefundedTotal.ShouldBe(0m);
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task RegisterRefund_unauthenticated_is_rejected()
    {
        var order = await SeedOrderAsync();
        var payment = await PayAsync(order, 300m);
        _unitOfWork.Reset();
        var guest = new FakeCurrentUser(Guid.Empty) { IsAuthenticated = false, Role = null };

        var exception = await Should.ThrowAsync<AuthenticationException>(
            () => new RegisterRefundHandler(_payments, _orders, _clock, guest, _unitOfWork)
                .Handle(new RegisterRefundCommand(payment.PaymentId, 50m, "Motivo"), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.unauthenticated");
        _payments.Items.Single().RefundedTotal.ShouldBe(0m);
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Each_financial_use_case_invokes_the_unit_of_work_exactly_once()
    {
        var order = await SeedOrderAsync();

        var first = await PayAsync(order, 100m);
        _unitOfWork.SaveCount.ShouldBe(1);
        _unitOfWork.Reset();

        var second = await PayAsync(order, 100m);
        _unitOfWork.SaveCount.ShouldBe(1);
        _unitOfWork.Reset();

        await NewRefundHandler().Handle(
            new RegisterRefundCommand(second.PaymentId, 50m, "Devolución parcial"),
            TestContext.Current.CancellationToken);
        _unitOfWork.SaveCount.ShouldBe(1);
        _unitOfWork.Reset();

        await NewVoidHandler().Handle(
            new VoidPaymentCommand(first.PaymentId, "Corrección"),
            TestContext.Current.CancellationToken);
        _unitOfWork.SaveCount.ShouldBe(1);
    }
}
