namespace Nina.Application.Common.Time;

/// <summary>
/// Zona horaria de negocio (America/Managua, UTC-6 sin horario de verano).
/// El calendario visible de pedidos y reportes usa esta zona; los instantes se persisten en UTC.
/// </summary>
public static class BusinessTimeZone
{
    public const string Id = "America/Managua";

    private static readonly TimeZoneInfo Zone = ResolveZone();

    public static DateTimeOffset ToLocal(DateTimeOffset instant) =>
        TimeZoneInfo.ConvertTime(instant.ToUniversalTime(), Zone);

    public static int GetYear(DateTimeOffset instant) => ToLocal(instant).Year;

    public static DateOnly GetDate(DateTimeOffset instant) => DateOnly.FromDateTime(ToLocal(instant).DateTime);

    private static TimeZoneInfo ResolveZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(Id);
        }
        catch (TimeZoneNotFoundException exception)
        {
            throw new InvalidOperationException(
                $"No se encontró la zona horaria de negocio '{Id}' en el sistema.",
                exception);
        }
    }
}
