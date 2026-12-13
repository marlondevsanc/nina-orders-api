namespace Nina.Application.Common.Abstractions;

/// <summary>
/// Reloj de la aplicación (FASE 1 §8.2). Application nunca usa <c>DateTimeOffset.UtcNow</c>
/// directamente: todos los instantes de auditoría (registro, pago, anulación, devolución,
/// cambio de estado) provienen de este puerto, implementado en Infrastructure/FASE 5.
/// </summary>
public interface IDateTime
{
    DateTimeOffset UtcNow { get; }
}
