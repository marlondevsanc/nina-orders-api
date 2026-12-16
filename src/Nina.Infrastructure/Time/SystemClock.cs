using Nina.Application.Common.Abstractions;

namespace Nina.Infrastructure.Time;

/// <summary>Reloj del sistema en UTC; Application solo ve el puerto <see cref="IDateTime"/>.</summary>
public sealed class SystemClock : IDateTime
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
