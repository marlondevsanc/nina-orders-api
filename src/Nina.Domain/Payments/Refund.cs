using Nina.Domain.Common;

namespace Nina.Domain.Payments;

/// <summary>
/// Devolución de dinero efectivamente recibido, vinculada a su pago original (§5.4, §6.1).
/// Entidad hijo del agregado Payment, append-only: nunca se actualiza ni se borra (§18.8).
/// Motivo obligatorio (reason NOT NULL, §7.1).
/// </summary>
public class Refund
{
    private Refund()
    {
    }

    public Guid Id { get; private set; }

    public Guid PaymentId { get; private set; }

    public Money Amount { get; private set; }

    public DateTimeOffset RefundedAt { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public Guid CreatedBy { get; private set; }

    internal static Refund Create(Guid paymentId, Money amount, DateTimeOffset refundedAt, string reason, Guid createdBy)
    {
        return new Refund
        {
            Id = Guid.NewGuid(),
            PaymentId = paymentId,
            Amount = amount,
            RefundedAt = refundedAt,
            Reason = reason,
            CreatedBy = createdBy,
        };
    }
}
