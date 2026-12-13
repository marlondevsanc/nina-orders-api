namespace Nina.Application.Common.Reporting;

/// <summary>
/// Base temporal de las ventas para informes — decisión <b>D-06</b> (FASE 1 §15):
/// opción (c), "ambas series disponibles como filtro" <c>basis=registered|delivered</c>
/// con default <c>registered</c>.
/// </summary>
/// <remarks>
/// El filtro lo aplican los handlers de ventas (resumen, serie de ingresos e informe de
/// ventas): <see cref="Registered"/> usa la serie de pedidos no cancelados por
/// <c>registered_at</c> (§5.6) y <see cref="Delivered"/> la de pedidos entregados por su
/// fecha de entrega. La portabilidad de cada serie a sus propias fechas ya la define el
/// puerto <c>ISalesQueries</c> (§5.6: nunca se mezclan criterios de fecha).
/// </remarks>
public enum SalesBasis
{
    /// <summary>Pedidos no cancelados por <c>registered_at</c> — default de D-06.</summary>
    Registered = 0,

    /// <summary>Solo pedidos entregados por su fecha de entrega (D-06, opción (b)/(c)).</summary>
    Delivered = 1,
}
