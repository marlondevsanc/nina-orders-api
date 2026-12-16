using Nina.Application.Common.Validation;

namespace Nina.Application.Common.Exceptions;

/// <summary>
/// Base de las excepciones de Application. Junto con las excepciones de dominio
/// (<c>DomainException</c>) define la taxonomía de errores que FASE 5 mapea a HTTP:
/// validación → 400, credenciales/sin sesión → 401, autorización (rol) → 403,
/// no encontrado → 404, dominio → 409/422, conflicto de concurrencia → 409.
/// </summary>
public abstract class AppException : Exception
{
    public string Code { get; }

    protected AppException(string code, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Code = code;
    }
}

/// <summary>Recursos inexistentes (cliente, producto, pedido, pago, usuario).</summary>
public sealed class NotFoundException : AppException
{
    public NotFoundException(string code, string message)
        : base(code, message)
    {
    }
}

/// <summary>Sin sesión o credenciales inválidas (login y operaciones que exigen autenticación) → 401.</summary>
public sealed class AuthenticationException : AppException
{
    public AuthenticationException(string code, string message)
        : base(code, message)
    {
    }
}

/// <summary>
/// Solicitud autenticada sin el rol requerido (D-17: anulaciones y devoluciones
/// son solo <c>Admin</c>). El mapeo a HTTP (403) es de FASE 5.
/// </summary>
public sealed class AuthorizationException : AppException
{
    public AuthorizationException(string code, string message)
        : base(code, message)
    {
    }
}

/// <summary>Datos de entrada inválidos detectados por Application antes de tocar el dominio.</summary>
public sealed class ValidationException : AppException
{
    public IReadOnlyList<ValidationError> Errors { get; }

    public ValidationException(IReadOnlyList<ValidationError> errors)
        : base("validation.failed", Flatten(errors))
    {
        Errors = errors;
    }

    private static string Flatten(IReadOnlyList<ValidationError> errors) =>
        errors.Count == 0
            ? "La solicitud contiene datos inválidos."
            : string.Join(" ", errors.Select(error => error.Message));
}

/// <summary>
/// Conflicto de concurrencia optimista (<c>RowVersion</c>): la operación se intentó sobre
/// una versión que otra transacción ya modificó. La API lo traducirá a HTTP 409.
/// </summary>
public sealed class ConcurrencyException : AppException
{
    public ConcurrencyException(string code, string message, Exception? innerException = null)
        : base(code, message, innerException)
    {
    }
}
