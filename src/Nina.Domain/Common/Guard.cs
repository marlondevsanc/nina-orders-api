namespace Nina.Domain.Common;

/// <summary>Guardas internas de validación de datos de entrada del dominio.</summary>
internal static class Guard
{
    public static string RequiredText(string? value, string errorCode, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainValidationException(errorCode, $"El campo '{fieldName}' es obligatorio.");
        }

        return value.Trim();
    }

    public static Guid RequiredId(Guid value, string errorCode, string fieldName)
    {
        if (value == Guid.Empty)
        {
            throw new DomainValidationException(errorCode, $"El campo '{fieldName}' es obligatorio.");
        }

        return value;
    }

    public static T Required<T>(T? value, string errorCode, string fieldName)
        where T : class
    {
        if (value is null)
        {
            throw new DomainValidationException(errorCode, $"El campo '{fieldName}' es obligatorio.");
        }

        return value;
    }
}
