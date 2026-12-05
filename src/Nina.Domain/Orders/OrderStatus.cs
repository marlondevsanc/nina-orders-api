namespace Nina.Domain.Orders;

/// <summary>
/// Estados del pedido (§5.3). Entregado y Cancelado son estados finales.
/// Los valores deben coincidir con el CHECK de la tabla orders (D-08: text + CHECK).
/// </summary>
public enum OrderStatus
{
    Pendiente = 0,
    Confirmado = 1,
    EnPreparacion = 2,
    EnReparto = 3,
    Entregado = 4,
    Cancelado = 5,
}
