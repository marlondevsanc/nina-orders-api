using Nina.Domain.Common;

namespace Nina.Domain.Orders;

/// <summary>
/// Servicio de dominio con los cálculos del pedido (§8.2: OrderCalculator).
/// Fórmula del total: <c>total = Σ (cantidad_i × precio_unitario_i)</c> (§5.1),
/// calculada siempre en el servidor, nunca confiando en un total recibido.
/// </summary>
public static class OrderCalculator
{
    public static Money ComputeSubtotal(Money unitPrice, int quantity)
    {
        if (quantity <= 0)
        {
            throw new DomainValidationException(
                "order.line_quantity_invalid",
                "La cantidad de la línea debe ser mayor que cero.");
        }

        return unitPrice * quantity;
    }

    public static Money ComputeTotal(IEnumerable<Money> subtotals)
    {
        Guard.Required(subtotals, "order.lines_required", "subtotals");

        var total = Money.Zero;
        foreach (var subtotal in subtotals)
        {
            total += subtotal;
        }

        if (total.IsNegative)
        {
            throw new DomainValidationException(
                "order.total_negative",
                "El total del pedido no puede ser negativo.");
        }

        return total;
    }
}
