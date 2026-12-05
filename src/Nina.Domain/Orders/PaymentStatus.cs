namespace Nina.Domain.Orders;

/// <summary>
/// Estado del pago del pedido, derivado del cobro neto (§5.3, revisión 1.2 §18.3).
/// Se calcula con evaluación ordenada: Excedente → Pagado → Parcial → SinPago (§19.3).
/// </summary>
public enum PaymentStatus
{
    SinPago = 0,
    Parcial = 1,
    Pagado = 2,
    Excedente = 3,
}
