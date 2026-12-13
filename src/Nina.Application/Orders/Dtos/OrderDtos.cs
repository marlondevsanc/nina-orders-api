using Nina.Application.Common.Financials;
using Nina.Domain.Orders;
using Nina.Domain.Payments;

namespace Nina.Application.Orders.Dtos;

public sealed record OrderLineDto(
    Guid? ProductId,
    string ProductName,
    decimal UnitPrice,
    int Quantity,
    decimal Subtotal)
{
    public static OrderLineDto From(OrderLine line) =>
        new(line.ProductId, line.ProductName, line.UnitPrice.Amount, line.Quantity, line.Subtotal.Amount);
}

public sealed record OrderStatusHistoryDto(
    OrderStatus FromStatus,
    OrderStatus ToStatus,
    DateTimeOffset ChangedAt,
    Guid ChangedBy,
    string? Reason)
{
    public static OrderStatusHistoryDto From(OrderStatusHistoryEntry entry) =>
        new(entry.FromStatus, entry.ToStatus, entry.ChangedAt, entry.ChangedBy, entry.Reason);
}

/// <summary>Resumen de pedido para listados (sin datos financieros derivados).</summary>
public sealed record OrderListItemDto(
    Guid OrderId,
    string OrderNumber,
    Guid ClientId,
    string ClientName,
    DateTimeOffset RegisteredAt,
    OrderStatus Status,
    PaymentStatus PaymentStatus,
    decimal Total,
    int LineCount)
{
    public static OrderListItemDto From(Order order) =>
        new(
            order.Id,
            order.OrderNumber.Value,
            order.ClientId,
            order.ClientNameSnapshot,
            order.RegisteredAt,
            order.Status,
            order.PaymentStatus,
            order.Total.Amount,
            order.Lines.Count);
}

/// <summary>
/// Detalle de pedido con snapshots históricos, líneas, historial de estados y la posición
/// financiera calculada en Application (§5.7) a partir de los pagos del pedido.
/// </summary>
public sealed record OrderDetailDto(
    Guid OrderId,
    string OrderNumber,
    Guid ClientId,
    string ClientName,
    string ClientPhone,
    string DeliveryAddress,
    DateTimeOffset RegisteredAt,
    DateTimeOffset? ScheduledDeliveryAt,
    OrderStatus Status,
    PaymentStatus PaymentStatus,
    decimal Total,
    decimal ActivePayments,
    decimal Refunds,
    decimal PendingBalance,
    decimal Excess,
    Guid CreatedBy,
    IReadOnlyList<OrderLineDto> Lines,
    IReadOnlyList<OrderStatusHistoryDto> StatusHistory)
{
    public static OrderDetailDto From(Order order, IEnumerable<Payment> payments)
    {
        var (active, refunds) = PaymentTotals.Compute(payments);

        return new OrderDetailDto(
            order.Id,
            order.OrderNumber.Value,
            order.ClientId,
            order.ClientNameSnapshot,
            order.ClientPhoneSnapshot,
            order.DeliveryAddressSnapshot,
            order.RegisteredAt,
            order.ScheduledDeliveryAt,
            order.Status,
            order.PaymentStatus,
            order.Total.Amount,
            active.Amount,
            refunds.Amount,
            order.GetSaldoPendiente(active, refunds).Amount,
            order.GetExcedente(active, refunds).Amount,
            order.CreatedBy,
            order.Lines.Select(OrderLineDto.From).ToList(),
            order.StatusHistory.Select(OrderStatusHistoryDto.From).ToList());
    }
}
