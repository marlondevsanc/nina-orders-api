namespace Nina.Domain.Common;

/// <summary>Regla de negocio relacionada con pedidos incumplida.</summary>
public sealed class OrderRuleException : DomainException
{
    public OrderRuleException(string code, string message)
        : base(code, message)
    {
    }
}
