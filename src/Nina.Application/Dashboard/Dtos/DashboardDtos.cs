namespace Nina.Application.Dashboard.Dtos;

/// <summary>
/// KPIs del período (§4 M7): pedidos registrados y entregados en el rango, entregas
/// programadas (<c>scheduled_delivery_at</c> dentro del rango) y el pendiente por cobrar
/// actual sobre pedidos no cancelados. Cada métrica conserva su propio criterio temporal.
/// </summary>
public sealed record DashboardSummaryDto(
    int OrdersRegistered,
    decimal OrdersRegisteredTotal,
    int OrdersDelivered,
    int ScheduledDeliveries,
    decimal PendingBalances);
