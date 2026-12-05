namespace Nina.Domain.Common;

/// <summary>
/// Base de todas las excepciones de negocio del dominio.
/// <see cref="Code"/> es un código de error estable para mapear a ProblemDetails (§11.6 de la FASE 1).
/// </summary>
public abstract class DomainException : Exception
{
    public string Code { get; }

    protected DomainException(string code, string message)
        : base(message)
    {
        Code = code;
    }
}
