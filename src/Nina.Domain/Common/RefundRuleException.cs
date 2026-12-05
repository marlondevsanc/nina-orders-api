namespace Nina.Domain.Common;

/// <summary>Regla de negocio relacionada con devoluciones incumplida.</summary>
public sealed class RefundRuleException : DomainException
{
    public RefundRuleException(string code, string message)
        : base(code, message)
    {
    }
}
