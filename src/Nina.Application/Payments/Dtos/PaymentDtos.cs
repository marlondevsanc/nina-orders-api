using Nina.Domain.Payments;

namespace Nina.Application.Payments.Dtos;

/// <summary>DTO de pago (agregado independiente ligado al pedido por OrderId, §6.3).</summary>
public sealed record PaymentDto(
    Guid PaymentId,
    Guid OrderId,
    decimal Amount,
    PaymentMethod Method,
    DateTimeOffset PaidAt,
    bool IsVoided,
    DateTimeOffset? VoidedAt,
    Guid? VoidedBy,
    string? VoidReason,
    string? Reference,
    decimal RefundedTotal)
{
    public static PaymentDto From(Payment payment) =>
        new(
            payment.Id,
            payment.OrderId,
            payment.Amount.Amount,
            payment.Method,
            payment.PaidAt,
            payment.IsVoided,
            payment.VoidedAt,
            payment.VoidedBy,
            payment.VoidReason,
            payment.Reference,
            payment.RefundedTotal.Amount);
}

/// <summary>DTO de devolución (hijo append-only del pago, §6.1).</summary>
public sealed record RefundDto(
    Guid RefundId,
    Guid PaymentId,
    decimal Amount,
    DateTimeOffset RefundedAt,
    string Reason,
    Guid CreatedBy)
{
    public static RefundDto From(Refund refund) =>
        new(refund.Id, refund.PaymentId, refund.Amount.Amount, refund.RefundedAt, refund.Reason, refund.CreatedBy);
}
