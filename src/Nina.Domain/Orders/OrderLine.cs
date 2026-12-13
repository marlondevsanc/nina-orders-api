using Nina.Domain.Common;
using Nina.Domain.Products;

namespace Nina.Domain.Orders;

/// <summary>
/// Línea del pedido (hijo del agregado Order): snapshot de producto, cantidad,
/// precio unitario histórico e importe de la línea (§5.2, §6.1).
/// Inmutable una vez creada: cambios posteriores del producto no la afectan.
/// </summary>
public class OrderLine
{
    private OrderLine()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    /// <summary>Referencia no bloqueante al producto; puede ser <c>null</c> en el historial (§5.2).</summary>
    public Guid? ProductId { get; private set; }

    public string ProductName { get; private set; } = string.Empty;

    public Money UnitPrice { get; private set; }

    public int Quantity { get; private set; }

    public Money Subtotal { get; private set; }

    internal static OrderLine Create(Guid orderId, Product product, int quantity)
    {
        Guard.RequiredId(orderId, "order.line_order_id_required", "orderId");
        Guard.Required(product, "order.line_product_required", "product");

        if (quantity <= 0)
        {
            throw new DomainValidationException(
                "order.line_quantity_invalid",
                "La cantidad de la línea debe ser mayor que cero.");
        }

        product.EnsureUsableForNewOrder();

        return new OrderLine
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            ProductId = product.Id,
            ProductName = product.Name,
            UnitPrice = product.UnitPrice,
            Quantity = quantity,
            Subtotal = OrderCalculator.ComputeSubtotal(product.UnitPrice, quantity),
        };
    }
}
