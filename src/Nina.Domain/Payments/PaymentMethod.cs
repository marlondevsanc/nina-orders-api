namespace Nina.Domain.Payments;

/// <summary>
/// Método de pago propio de cada pago (§5.3, §17.1): el método no es estado del pedido.
/// Un mismo pedido admite pagos con métodos distintos (§5.5).
/// Son valores de un enum, no estrategias (§10.2); la lista puede crecer cuando el negocio lo requiera.
/// </summary>
public enum PaymentMethod
{
    Efectivo = 0,
    Transferencia = 1,
    Tarjeta = 2,
}
