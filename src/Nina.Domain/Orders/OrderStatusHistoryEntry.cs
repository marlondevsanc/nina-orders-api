namespace Nina.Domain.Orders;

/// <summary>
/// Entrada de auditoría de un cambio de estado del pedido (D-09: tabla
/// order_status_history desde el inicio): de → a, cuándo, quién y por qué.
/// </summary>
public class OrderStatusHistoryEntry
{
    private OrderStatusHistoryEntry()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public OrderStatus FromStatus { get; private set; }

    public OrderStatus ToStatus { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    public Guid ChangedBy { get; private set; }

    public string? Reason { get; private set; }

    internal static OrderStatusHistoryEntry Create(
        Guid orderId,
        OrderStatus fromStatus,
        OrderStatus toStatus,
        DateTimeOffset changedAt,
        Guid changedBy,
        string? reason)
    {
        return new OrderStatusHistoryEntry
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            ChangedAt = changedAt,
            ChangedBy = changedBy,
            Reason = reason,
        };
    }
}
