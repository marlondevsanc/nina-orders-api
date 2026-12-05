using Nina.Domain.Common;

namespace Nina.Domain.Orders;

/// <summary>Transición de estado del pedido inválida según la máquina de estados (§5.3).</summary>
public sealed class InvalidOrderTransitionException : DomainException
{
    public OrderStatus From { get; }

    public OrderStatus To { get; }

    public InvalidOrderTransitionException(OrderStatus from, OrderStatus to)
        : base("order.invalid_transition", $"Transición de estado inválida: {from} → {to}.")
    {
        From = from;
        To = to;
    }
}
