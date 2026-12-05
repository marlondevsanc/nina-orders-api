namespace Nina.Domain.Common;

/// <summary>Regla de negocio relacionada con pagos incumplida (saldo, anulación).</summary>
public sealed class PaymentRuleException : DomainException
{
    public PaymentRuleException(string code, string message)
        : base(code, message)
    {
    }
}
