using Nina.Domain.Clients;
using Nina.Domain.Common;

namespace Nina.Domain.Orders;

/// <summary>
/// Agregado raíz Order (§6.3): cabecera con snapshots del cliente/dirección + sus líneas.
/// No contiene pagos como hijos: Payment es un agregado independiente ligado por OrderId.
/// </summary>
public class Order
{
    private static readonly Dictionary<OrderStatus, OrderStatus[]> AllowedTransitions = new()
    {
        [OrderStatus.Pendiente] = [OrderStatus.Confirmado, OrderStatus.Cancelado],
        [OrderStatus.Confirmado] = [OrderStatus.EnPreparacion, OrderStatus.Cancelado],
        [OrderStatus.EnPreparacion] = [OrderStatus.EnReparto, OrderStatus.Cancelado],
        [OrderStatus.EnReparto] = [OrderStatus.Entregado, OrderStatus.Cancelado],
        [OrderStatus.Entregado] = [],
        [OrderStatus.Cancelado] = [],
    };

    private readonly List<OrderLine> _lines = [];
    private readonly List<OrderStatusHistoryEntry> _statusHistory = [];

    private Order()
    {
    }

    public Guid Id { get; private set; }

    public OrderNumber OrderNumber { get; private set; } = null!;

    public Guid ClientId { get; private set; }

    public string ClientNameSnapshot { get; private set; } = string.Empty;

    public string ClientPhoneSnapshot { get; private set; } = string.Empty;

    public string DeliveryAddressSnapshot { get; private set; } = string.Empty;

    public DateTimeOffset RegisteredAt { get; private set; }

    /// <summary>Fecha programada de entrega; <c>null</c> cuando no tiene horario programado.</summary>
    public DateTimeOffset? ScheduledDeliveryAt { get; private set; }

    public OrderStatus Status { get; private set; }

    public PaymentStatus PaymentStatus { get; private set; }

    public Money Total { get; private set; }

    public Guid CreatedBy { get; private set; }

    /// <summary>Token de concurrencia optimista del agregado (§18.8); la estrategia EF es FASE 4.</summary>
    public int RowVersion { get; private set; }

    public IReadOnlyList<OrderLine> Lines => _lines;

    public IReadOnlyList<OrderStatusHistoryEntry> StatusHistory => _statusHistory;

    public static Order Create(
        OrderNumber orderNumber,
        Client client,
        string deliveryAddress,
        DateTimeOffset registeredAt,
        DateTimeOffset? scheduledDeliveryAt,
        Guid createdBy,
        IEnumerable<OrderLineInput> lines)
    {
        var number = Guard.Required(orderNumber, "order.number_required", "orderNumber");
        var owner = Guard.Required(client, "order.client_required", "client");
        var address = Guard.RequiredText(deliveryAddress, "order.delivery_address_required", "deliveryAddress");
        Guard.RequiredId(createdBy, "order.created_by_required", "createdBy");
        Guard.Required(lines, "order.lines_required", "lines");

        owner.EnsureUsableForNewOrder();

        var inputs = lines.ToList();
        if (inputs.Count == 0)
        {
            throw new DomainValidationException(
                "order.at_least_one_line",
                "El pedido debe tener al menos una línea.");
        }

        // Todas las líneas se validan y construyen ANTES de instanciar el agregado:
        // si alguna es rechazada (producto inactivo, cantidad inválida, …) no existe
        // un pedido parcialmente construido.
        var orderId = Guid.NewGuid();
        var builtLines = new List<OrderLine>(inputs.Count);
        foreach (var input in inputs)
        {
            builtLines.Add(OrderLine.Create(orderId, input.Product, input.Quantity));
        }

        var order = new Order
        {
            Id = orderId,
            OrderNumber = number,
            ClientId = owner.Id,
            ClientNameSnapshot = owner.Name,
            ClientPhoneSnapshot = owner.Phone,
            DeliveryAddressSnapshot = address,
            RegisteredAt = registeredAt,
            ScheduledDeliveryAt = scheduledDeliveryAt,
            Status = OrderStatus.Pendiente,
            CreatedBy = createdBy,
            RowVersion = 0,
        };

        order._lines.AddRange(builtLines);

        order.Total = OrderCalculator.ComputeTotal(order._lines.Select(line => line.Subtotal));
        order.PaymentStatus = PaymentStatusResolver.Resolve(order.Total, Money.Zero, Money.Zero);
        return order;
    }

    /// <summary>Máquina de estados centralizada (§5.3): una transición inválida es error de negocio.</summary>
    public static bool CanTransition(OrderStatus from, OrderStatus to) =>
        AllowedTransitions.TryGetValue(from, out var targets) && targets.Contains(to);

    public void ChangeStatus(OrderStatus to, DateTimeOffset changedAt, Guid changedBy, string? reason = null)
    {
        if (!CanTransition(Status, to))
        {
            throw new InvalidOrderTransitionException(Status, to);
        }

        Guard.RequiredId(changedBy, "order.changed_by_required", "changedBy");

        string? normalizedReason = null;
        if (to == OrderStatus.Cancelado)
        {
            normalizedReason = Guard.RequiredText(reason, "order.cancel_reason_required", "reason");
        }
        else if (!string.IsNullOrWhiteSpace(reason))
        {
            normalizedReason = reason.Trim();
        }

        var from = Status;
        Status = to;
        RowVersion++;
        _statusHistory.Add(OrderStatusHistoryEntry.Create(Id, from, to, changedAt, changedBy, normalizedReason));
    }

    /// <summary>Cancelación del pedido (§5.3, D-03): no toca pagos; conserva líneas, importes e historial.</summary>
    public void Cancel(DateTimeOffset changedAt, Guid changedBy, string reason) =>
        ChangeStatus(OrderStatus.Cancelado, changedAt, changedBy, reason);

    /// <summary>
    /// Valida un nuevo pago (§5.4 regla 7, §5.5). Los pagos activos y devoluciones los
    /// calcula la capa Application en la misma transacción (§5.7).
    /// <para>
    /// <b>D-04 aprobado:</b> los sobrepagos <b>no</b> se bloquean — un pago que exceda el
    /// total del pedido se acepta y el excedente queda representado en el modelo financiero
    /// (<see cref="GetExcedente"/> / estado <c>Excedente</c>).
    /// </para>
    /// </summary>
    public void EnsureCanRegisterPayment(Money amount, Money activePayments, Money refunds)
    {
        if (Status == OrderStatus.Cancelado)
        {
            throw new OrderRuleException(
                "order.payment_on_canceled",
                $"No se pueden registrar pagos sobre el pedido {OrderNumber} porque está cancelado.");
        }

        ValidateFinancialInputs(activePayments, refunds);

        if (!amount.IsPositive)
        {
            throw new DomainValidationException(
                "payment.amount_not_positive",
                "El monto del pago debe ser mayor que cero.");
        }
    }

    /// <summary>
    /// Recalcula <c>payment_status</c> y participa en la concurrencia optimista (§18.9, §19.2):
    /// toda operación financiera incrementa <c>row_version</c>, aunque el estado no cambie de valor.
    /// </summary>
    public void ApplyFinancialUpdate(Money activePayments, Money refunds)
    {
        ValidateFinancialInputs(activePayments, refunds);
        PaymentStatus = PaymentStatusResolver.Resolve(Total, activePayments, refunds);
        RowVersion++;
    }

    /// <summary>Saldo por cobrar de este pedido (§18.2). Nunca negativo.</summary>
    public Money GetSaldoPendiente(Money activePayments, Money refunds)
    {
        ValidateFinancialInputs(activePayments, refunds);
        return PaymentStatusResolver.ComputeSaldoPendiente(Total, activePayments, refunds);
    }

    /// <summary>
    /// Excedente (sobrepago) de este pedido (D-04, §18.1):
    /// <c>excedente = max(0, pagos_activos − devoluciones − total)</c>. Nunca negativo.
    /// </summary>
    public Money GetExcedente(Money activePayments, Money refunds)
    {
        ValidateFinancialInputs(activePayments, refunds);
        return PaymentStatusResolver.ComputeExcedente(Total, activePayments, refunds);
    }

    private static void ValidateFinancialInputs(Money activePayments, Money refunds)
    {
        if (activePayments.IsNegative || refunds.IsNegative)
        {
            throw new DomainValidationException(
                "order.financial_inputs_invalid",
                "Los importes de pagos activos y devoluciones no pueden ser negativos.");
        }

        if (refunds > activePayments)
        {
            throw new DomainValidationException(
                "order.financial_inputs_invalid",
                "Las devoluciones acumuladas no pueden superar los pagos activos.");
        }
    }
}
