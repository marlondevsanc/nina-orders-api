namespace Nina.Application.Abstractions;

/// <summary>Puerto de lectura del dashboard (KPIs del día, §4 M7).</summary>
public interface IDashboardQueries
{
    /// <summary>
    /// Conteo de pedidos con <c>scheduled_delivery_at</c> dentro de <c>[fromUtc, toUtc)</c>.
    /// El rango del día en America/Managua lo convierte el borde de la API (§12.1).
    /// </summary>
    Task<int> CountScheduledDeliveriesAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default);
}
