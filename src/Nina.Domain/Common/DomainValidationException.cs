namespace Nina.Domain.Common;

/// <summary>Datos de entrada inválidos detectados por el propio dominio.</summary>
public sealed class DomainValidationException : DomainException
{
    public DomainValidationException(string code, string message)
        : base(code, message)
    {
    }
}
