namespace Nina.Application.Abstractions;

/// <summary>
/// Puerto de lectura de ventas (§8.2: contratos de consulta específicos por necesidad).
/// Todas las consultas se ejecutan con instantes UTC ya convertidos en el borde de la API
/// (§12.1: los filtros se interpretan en America/Managua y se convierten a UTC antes de llegar aquí).
/// </summary>
public interface ISalesQueries
{
    /// <summary>
    /// Una fila por día calendario (America/Managua) dentro del rango <c>[fromUtc, toUtc)</c>.
    /// Criterios temporales distintos por métrica (§5.6): pedidos por <c>registered_at</c>,
    /// entregas por la fecha de transición a Entregado, cobros por <c>paid_at</c> y
    /// devoluciones por <c>refunded_at</c>. Nunca se mezclan.
    /// </summary>
    Task<IReadOnlyList<DailySalesRow>> GetDailyAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Saldos sobre pedidos no cancelados (no son flujos de rango): pendientes por cobrar
    /// y excedentes con los pagos activos y devoluciones actuales (§18.2, §18.1).
    /// No existe inventario ni stock en Nina (§3): "balances" es financiero, no de existencias.
    /// </summary>
    Task<OrderBalancesRow> GetOrderBalancesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Fila diaria de ventas; <c>Date</c> es el día calendario en America/Managua.</summary>
public sealed record DailySalesRow(
    DateOnly Date,
    int OrdersRegistered,
    decimal OrdersRegisteredTotal,
    int OrdersDelivered,
    decimal OrdersDeliveredTotal,
    decimal GrossCollections,
    decimal Refunds);

/// <summary>Saldos financieros (pendiente de cobrar y excedente) sobre pedidos no cancelados.</summary>
public sealed record OrderBalancesRow(decimal PendingBalances, decimal Excess);
