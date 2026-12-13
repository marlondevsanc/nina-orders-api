using Nina.Application.Common.Reporting;

namespace Nina.Application.Sales.Dtos;

/// <summary>
/// Resumen de ventas (§5.6). Cada métrica usa su propio criterio temporal y nunca se
/// mezclan: pedidos por <c>registered_at</c>, entregas por la transición a Entregado,
/// cobros por <c>paid_at</c> y devoluciones por <c>refunded_at</c>, en el rango
/// semiabierto <c>[from, to)</c>. <see cref="PendingBalances"/> y <see cref="Excess"/>
/// son saldos (no del rango): se calculan sobre todos los pedidos no cancelados.
/// <see cref="Basis"/>/<see cref="SalesCount"/>/<see cref="SalesTotal"/> aplican D-06:
/// las ventas del período según la base elegida (registered por defecto, delivered).
/// No hay concepto de inventario/stock en Nina (§3).
/// </summary>
public sealed record SalesSummaryDto(
    int OrdersRegisteredCount,
    decimal OrdersRegisteredTotal,
    int OrdersDeliveredCount,
    decimal OrdersDeliveredTotal,
    decimal GrossCollections,
    decimal Refunds,
    decimal NetIncome,
    decimal PendingBalances,
    decimal Excess,
    SalesBasis Basis,
    int SalesCount,
    decimal SalesTotal);

/// <summary>
/// Punto de la serie de ingresos por período (§10.2). <see cref="SalesCount"/> y
/// <see cref="SalesTotal"/> son las ventas del período según <see cref="Basis"/> (D-06);
/// la pareja <c>OrdersRegistered*</c> conserva siempre la serie de pedidos registrados.
/// </summary>
public sealed record IncomeSeriesDto(
    DateOnly Period,
    int OrdersRegistered,
    decimal OrdersRegisteredTotal,
    decimal GrossCollections,
    decimal Refunds,
    decimal NetIncome,
    SalesBasis Basis,
    int SalesCount,
    decimal SalesTotal);
