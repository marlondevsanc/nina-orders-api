using Nina.Application.Common.Exceptions;

namespace Nina.Application.Common.Validation;

/// <summary>Error de formato o de datos de entrada, con código estable para ProblemDetails.</summary>
public sealed record ValidationError(string Code, string Message, string? Field = null);

/// <summary>Mensaje (command/query) capaz de validar sus propios datos de entrada.</summary>
public interface IValidatable
{
    IReadOnlyList<ValidationError> Validate();
}

public static class ValidatableExtensions
{
    /// <summary>Lanza <see cref="ValidationException"/> si el mensaje tiene errores de entrada.</summary>
    public static void EnsureValid(this IValidatable message)
    {
        var errors = message.Validate();
        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}

/// <summary>
/// Helpers de validación de entrada de Application. Cubren solo reglas de forma que el
/// dominio no valida (ids, paginación, rangos de fecha, listas de ordenamiento): las reglas
/// de entidad siguen siendo responsabilidad única del dominio (FASE 3/3.1).
/// </summary>
public static class ValidationErrors
{
    public static void RequiredId(this List<ValidationError> errors, Guid value, string code, string field)
    {
        if (value == Guid.Empty)
        {
            errors.Add(new ValidationError(code, $"El campo '{field}' es obligatorio.", field));
        }
    }

    public static void RequiredText(this List<ValidationError> errors, string? value, string code, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add(new ValidationError(code, $"El campo '{field}' es obligatorio.", field));
        }
    }

    public static void PageRange(this List<ValidationError> errors, int page, int pageSize)
    {
        if (page < 1)
        {
            errors.Add(new ValidationError("filter.page_invalid", "La página debe ser mayor o igual a 1.", nameof(page)));
        }

        if (pageSize is < 1 or > Paging.PagingDefaults.MaxPageSize)
        {
            errors.Add(new ValidationError(
                "filter.page_size_invalid",
                $"El tamaño de página debe estar entre 1 y {Paging.PagingDefaults.MaxPageSize}.",
                nameof(pageSize)));
        }
    }

    /// <summary>Rango semiabierto <c>[from, to)</c>: ambos instantes requeridos y <c>from &lt; to</c>.</summary>
    public static void DateRange(this List<ValidationError> errors, DateTimeOffset from, DateTimeOffset to)
    {
        if (from == default)
        {
            errors.Add(new ValidationError("filter.from_required", "La fecha inicial es obligatoria.", nameof(from)));
        }

        if (to == default)
        {
            errors.Add(new ValidationError("filter.to_required", "La fecha final es obligatoria.", nameof(to)));
        }

        if (from != default && to != default && from >= to)
        {
            errors.Add(new ValidationError(
                "filter.range_invalid",
                "El rango de fechas es inválido: la fecha inicial debe ser anterior a la final.",
                nameof(from)));
        }
    }

    /// <summary>Rango opcional: ambos extremos juntos y <c>from &lt; to</c>; sin filtro si ambos son nulos.</summary>
    public static void OptionalDateRange(this List<ValidationError> errors, DateTimeOffset? from, DateTimeOffset? to)
    {
        if (from is null && to is null)
        {
            return;
        }

        if (from is null || to is null)
        {
            errors.Add(new ValidationError(
                "filter.range_required",
                "Debe indicar ambas fechas del rango o ninguna.",
                nameof(from)));
            return;
        }

        errors.DateRange(from.Value, to.Value);
    }

    /// <summary>Valor de enum con definición exacta (valores no definidos son error de entrada).</summary>
    public static void DefinedEnum<TEnum>(this List<ValidationError> errors, TEnum value, string code, string field)
        where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            errors.Add(new ValidationError(code, $"El campo '{field}' no tiene un valor válido.", field));
        }
    }

    public static void OneOf(this List<ValidationError> errors, string? value, string[] allowed, string code, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (!allowed.Contains(value, StringComparer.OrdinalIgnoreCase))
        {
            errors.Add(new ValidationError(
                code,
                $"El campo '{field}' admite los valores: {string.Join(", ", allowed)}.",
                field));
        }
    }
}
