using Nina.Domain.Common;

namespace Nina.Domain.Payments;

/// <summary>
/// Agregado raíz Payment independiente (§6.3): un pago con su propio método, anulación
/// (void) y devoluciones (Refund como hijo), ligado al pedido por OrderId.
/// </summary>
public class Payment
{
    private readonly List<Refund> _refunds = [];

    private Payment()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public Money Amount { get; private set; }

    public PaymentMethod Method { get; private set; }

    public DateTimeOffset PaidAt { get; private set; }

    public bool IsVoided { get; private set; }

    public string? Reference { get; private set; }

    /// <summary>Motivo de anulación; requerido cuando <see cref="IsVoided"/> es verdadero (§7.1).</summary>
    public string? VoidReason { get; private set; }

    /// <summary>Fecha y hora UTC en que se anuló el pago; requerida junto con la anulación (§5.4).</summary>
    public DateTimeOffset? VoidedAt { get; private set; }

    /// <summary>Identificador del usuario que anuló el pago; requerido junto con la anulación (§5.4).</summary>
    public Guid? VoidedBy { get; private set; }

    /// <summary>Suma de devoluciones del pago; siempre ≤ <see cref="Amount"/> (invariante §18.4).</summary>
    public Money RefundedTotal { get; private set; }

    public Guid CreatedBy { get; private set; }

    /// <summary>Token de concurrencia optimista del agregado (§18.8); la estrategia EF es FASE 4.</summary>
    public int RowVersion { get; private set; }

    public IReadOnlyList<Refund> Refunds => _refunds;

    public static Payment Create(
        Guid orderId,
        Money amount,
        PaymentMethod method,
        DateTimeOffset paidAt,
        string? reference,
        Guid createdBy)
    {
        Guard.RequiredId(orderId, "payment.order_id_required", "orderId");
        Guard.RequiredId(createdBy, "payment.created_by_required", "createdBy");

        if (!amount.IsPositive)
        {
            throw new DomainValidationException(
                "payment.amount_not_positive",
                "El monto del pago debe ser mayor que cero.");
        }

        if (!Enum.IsDefined(method))
        {
            throw new DomainValidationException(
                "payment.method_invalid",
                $"Método de pago inválido: {method}.");
        }

        return new Payment
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            Amount = amount,
            Method = method,
            PaidAt = paidAt,
            Reference = Normalize(reference),
            CreatedBy = createdBy,
            RefundedTotal = Money.Zero,
            RowVersion = 0,
        };
    }

    /// <summary>
    /// Anulación de un pago incorrecto (§5.4): conserva la fila, el importe original y el
    /// registro completo; el monto deja de contar en cobros y en el estado del pago.
    /// Trazabilidad obligatoria: <paramref name="voidedAt"/> (UTC), <paramref name="voidedBy"/> y
    /// <paramref name="reason"/>. Rechazada si el pago ya está anulado o si tiene devoluciones (§18.5).
    /// </summary>
    public void Void(DateTimeOffset voidedAt, Guid voidedBy, string reason)
    {
        if (IsVoided)
        {
            throw new PaymentRuleException(
                "payment.already_voided",
                $"El pago {Id} ya está anulado.");
        }

        if (RefundedTotal.IsPositive)
        {
            throw new PaymentRuleException(
                "payment.has_refunds",
                $"El pago {Id} tiene devoluciones asociadas y no puede anularse.");
        }

        Guard.RequiredId(voidedBy, "payment.voided_by_required", "voidedBy");

        if (voidedAt == default || voidedAt.Offset != TimeSpan.Zero)
        {
            throw new DomainValidationException(
                "payment.voided_at_invalid",
                "La fecha de anulación debe ser un instante UTC válido.");
        }

        var normalizedReason = Guard.RequiredText(reason, "payment.void_reason_required", "reason");

        IsVoided = true;
        VoidedAt = voidedAt;
        VoidedBy = voidedBy;
        VoidReason = normalizedReason;
        RowVersion++;
    }

    /// <summary>
    /// Devolución de dinero recibido (§5.4): motivo obligatorio, acumulado ≤ monto del pago
    /// (D-16(i), §18.4) y solo sobre pagos activos (§18.5). Cada devolución incrementa
    /// <see cref="RefundedTotal"/> y <see cref="RowVersion"/> (§18.8).
    /// </summary>
    public Refund RegisterRefund(Money amount, DateTimeOffset refundedAt, string reason, Guid createdBy)
    {
        if (IsVoided)
        {
            throw new RefundRuleException(
                "refund.on_voided_payment",
                $"No se pueden registrar devoluciones sobre el pago anulado {Id}.");
        }

        Guard.RequiredId(createdBy, "refund.created_by_required", "createdBy");

        if (!amount.IsPositive)
        {
            throw new DomainValidationException(
                "refund.amount_not_positive",
                "El monto de la devolución debe ser mayor que cero.");
        }

        var normalizedReason = Guard.RequiredText(reason, "refund.reason_required", "reason");

        if (RefundedTotal + amount > Amount)
        {
            throw new RefundRuleException(
                "refund.exceeds_payment_amount",
                $"La devolución de {amount} excede el importe devolvible del pago {Id} " +
                $"(ya devuelto: {RefundedTotal}, monto: {Amount}).");
        }

        var refund = Refund.Create(Id, amount, refundedAt, normalizedReason, createdBy);
        _refunds.Add(refund);
        RefundedTotal += amount;
        RowVersion++;
        return refund;
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
