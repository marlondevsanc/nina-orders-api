using Nina.Domain.Clients;
using Nina.Domain.Common;
using Nina.Domain.Orders;
using Nina.Domain.Products;
using Shouldly;

namespace Nina.UnitTests.Orders;

public class OrderStateMachineTests
{
    private static readonly Guid OperatorId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid AdminId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly DateTimeOffset Now =
        new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    private static Order NewOrder() =>
        Order.Create(
            OrderNumber.ForSequence(2026, 1),
            Client.Create("Ana López", "8888-0000"),
            "Casa #1, Managua",
            Now,
            null,
            OperatorId,
            [new OrderLineInput(Product.Create("Pollo asado", 150m), 2)]);

    private static void WalkTo(Order order, OrderStatus target)
    {
        while (order.Status != target)
        {
            var next = order.Status switch
            {
                OrderStatus.Pendiente => OrderStatus.Confirmado,
                OrderStatus.Confirmado => OrderStatus.EnPreparacion,
                OrderStatus.EnPreparacion => OrderStatus.EnReparto,
                OrderStatus.EnReparto => OrderStatus.Entregado,
                _ => throw new InvalidOperationException($"No se puede llegar a {target}."),
            };

            order.ChangeStatus(next, Now, OperatorId);
        }
    }

    [Fact]
    public void Creation_writes_no_history_entries()
    {
        NewOrder().StatusHistory.ShouldBeEmpty();
    }

    [Fact]
    public void Pendiente_to_Confirmado_records_history()
    {
        var order = NewOrder();

        order.ChangeStatus(OrderStatus.Confirmado, Now, OperatorId, "Confirmado por teléfono");

        order.Status.ShouldBe(OrderStatus.Confirmado);
        var entry = order.StatusHistory.Single();
        entry.FromStatus.ShouldBe(OrderStatus.Pendiente);
        entry.ToStatus.ShouldBe(OrderStatus.Confirmado);
        entry.ChangedAt.ShouldBe(Now);
        entry.ChangedBy.ShouldBe(OperatorId);
        entry.Reason.ShouldBe("Confirmado por teléfono");
        entry.OrderId.ShouldBe(order.Id);
        entry.Id.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public void Confirmado_to_EnPreparacion_is_allowed()
    {
        var order = NewOrder();
        order.ChangeStatus(OrderStatus.Confirmado, Now, OperatorId);

        order.ChangeStatus(OrderStatus.EnPreparacion, Now, OperatorId);

        order.Status.ShouldBe(OrderStatus.EnPreparacion);
    }

    [Fact]
    public void EnPreparacion_to_EnReparto_is_allowed()
    {
        var order = NewOrder();
        WalkTo(order, OrderStatus.EnPreparacion);

        order.ChangeStatus(OrderStatus.EnReparto, Now, OperatorId);

        order.Status.ShouldBe(OrderStatus.EnReparto);
    }

    [Fact]
    public void EnReparto_to_Entregado_is_allowed()
    {
        var order = NewOrder();
        WalkTo(order, OrderStatus.EnReparto);

        order.ChangeStatus(OrderStatus.Entregado, Now, OperatorId);

        order.Status.ShouldBe(OrderStatus.Entregado);
    }

    [Theory]
    [InlineData(OrderStatus.Pendiente)]
    [InlineData(OrderStatus.Confirmado)]
    [InlineData(OrderStatus.EnPreparacion)]
    [InlineData(OrderStatus.EnReparto)]
    public void Cancel_is_allowed_from_any_non_final_state(OrderStatus state)
    {
        var order = NewOrder();
        WalkTo(order, state);

        order.Cancel(Now, AdminId, "Cliente canceló el pedido");

        order.Status.ShouldBe(OrderStatus.Cancelado);
        var entry = order.StatusHistory.Last();
        entry.FromStatus.ShouldBe(state);
        entry.ToStatus.ShouldBe(OrderStatus.Cancelado);
        entry.Reason.ShouldBe("Cliente canceló el pedido");
    }

    [Fact]
    public void Cancel_without_reason_throws()
    {
        var order = NewOrder();

        var exception = Should.Throw<DomainValidationException>(() =>
        {
            order.Cancel(Now, AdminId, "   ");
        });

        exception.Code.ShouldBe("order.cancel_reason_required");
        order.Status.ShouldBe(OrderStatus.Pendiente);
    }

    [Theory]
    [InlineData(OrderStatus.Pendiente, OrderStatus.EnPreparacion)]
    [InlineData(OrderStatus.Pendiente, OrderStatus.EnReparto)]
    [InlineData(OrderStatus.Pendiente, OrderStatus.Entregado)]
    [InlineData(OrderStatus.Confirmado, OrderStatus.Pendiente)]
    [InlineData(OrderStatus.Confirmado, OrderStatus.EnReparto)]
    [InlineData(OrderStatus.EnPreparacion, OrderStatus.Confirmado)]
    [InlineData(OrderStatus.EnReparto, OrderStatus.EnPreparacion)]
    public void Invalid_transitions_throw(OrderStatus from, OrderStatus to)
    {
        var order = NewOrder();
        WalkTo(order, from);

        var exception = Should.Throw<InvalidOrderTransitionException>(() =>
        {
            order.ChangeStatus(to, Now, OperatorId);
        });

        exception.Code.ShouldBe("order.invalid_transition");
        exception.From.ShouldBe(from);
        exception.To.ShouldBe(to);
        order.Status.ShouldBe(from);
    }

    [Fact]
    public void Self_transition_throws()
    {
        var order = NewOrder();

        var exception = Should.Throw<InvalidOrderTransitionException>(() =>
        {
            order.ChangeStatus(OrderStatus.Pendiente, Now, OperatorId);
        });

        exception.Code.ShouldBe("order.invalid_transition");
    }

    [Fact]
    public void Entregado_is_a_final_state()
    {
        var order = NewOrder();
        WalkTo(order, OrderStatus.Entregado);

        Should.Throw<InvalidOrderTransitionException>(() =>
        {
            order.ChangeStatus(OrderStatus.Confirmado, Now, OperatorId);
        });
        Should.Throw<InvalidOrderTransitionException>(() =>
        {
            order.Cancel(Now, AdminId, "motivo");
        });

        order.Status.ShouldBe(OrderStatus.Entregado);
    }

    [Fact]
    public void Cancelado_is_a_final_state()
    {
        var order = NewOrder();
        order.Cancel(Now, AdminId, "motivo");

        Should.Throw<InvalidOrderTransitionException>(() =>
        {
            order.ChangeStatus(OrderStatus.Confirmado, Now, OperatorId);
        });
        Should.Throw<InvalidOrderTransitionException>(() =>
        {
            order.Cancel(Now, AdminId, "otro motivo");
        });

        order.Status.ShouldBe(OrderStatus.Cancelado);
    }

    [Fact]
    public void Each_status_change_bumps_row_version_and_appends_history()
    {
        var order = NewOrder();

        order.ChangeStatus(OrderStatus.Confirmado, Now, OperatorId);
        order.ChangeStatus(OrderStatus.EnPreparacion, Now, OperatorId);
        order.ChangeStatus(OrderStatus.EnReparto, Now, OperatorId);

        order.RowVersion.ShouldBe(3);
        order.StatusHistory.Count.ShouldBe(3);
        order.StatusHistory[0].ToStatus.ShouldBe(OrderStatus.Confirmado);
        order.StatusHistory[1].FromStatus.ShouldBe(OrderStatus.Confirmado);
        order.StatusHistory[1].ToStatus.ShouldBe(OrderStatus.EnPreparacion);
        order.StatusHistory[2].ToStatus.ShouldBe(OrderStatus.EnReparto);
    }

    [Fact]
    public void Status_change_with_empty_changed_by_throws()
    {
        var order = NewOrder();

        var exception = Should.Throw<DomainValidationException>(() =>
        {
            order.ChangeStatus(OrderStatus.Confirmado, Now, Guid.Empty);
        });

        exception.Code.ShouldBe("order.changed_by_required");
        order.Status.ShouldBe(OrderStatus.Pendiente);
        order.RowVersion.ShouldBe(0);
    }

    [Fact]
    public void Optional_reason_is_trimmed_and_kept_for_non_cancel_transitions()
    {
        var order = NewOrder();

        order.ChangeStatus(OrderStatus.Confirmado, Now, OperatorId, "  llamada del cliente  ");

        order.StatusHistory.Single().Reason.ShouldBe("llamada del cliente");
    }

    [Fact]
    public void Non_cancel_transition_without_reason_records_null_reason()
    {
        var order = NewOrder();

        order.ChangeStatus(OrderStatus.Confirmado, Now, OperatorId);

        order.StatusHistory.Single().Reason.ShouldBeNull();
    }

    [Fact]
    public void CanTransition_matches_the_documented_state_machine()
    {
        Order.CanTransition(OrderStatus.Pendiente, OrderStatus.Confirmado).ShouldBeTrue();
        Order.CanTransition(OrderStatus.Pendiente, OrderStatus.Cancelado).ShouldBeTrue();
        Order.CanTransition(OrderStatus.Confirmado, OrderStatus.Cancelado).ShouldBeTrue();
        Order.CanTransition(OrderStatus.EnPreparacion, OrderStatus.Cancelado).ShouldBeTrue();
        Order.CanTransition(OrderStatus.EnReparto, OrderStatus.Cancelado).ShouldBeTrue();
        Order.CanTransition(OrderStatus.EnReparto, OrderStatus.Entregado).ShouldBeTrue();

        Order.CanTransition(OrderStatus.Pendiente, OrderStatus.EnReparto).ShouldBeFalse();
        Order.CanTransition(OrderStatus.Entregado, OrderStatus.Cancelado).ShouldBeFalse();
        Order.CanTransition(OrderStatus.Cancelado, OrderStatus.Confirmado).ShouldBeFalse();
        Order.CanTransition(OrderStatus.Pendiente, OrderStatus.Pendiente).ShouldBeFalse();
    }
}
