using Nina.Domain.Common;

namespace Nina.Domain.Products;

/// <summary>
/// Producto del catálogo: nombre, descripción y precio de venta vigente (§6.1).
/// Sin inventario ni costos (§3). Sin borrado físico: se desactiva (§7.2).
/// </summary>
public class Product
{
    private Product()
    {
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public Money UnitPrice { get; private set; }

    public bool IsActive { get; private set; }

    public static Product Create(string name, Money unitPrice, string? description = null)
    {
        if (unitPrice.IsNegative)
        {
            throw new DomainValidationException(
                "product.price_negative",
                "El precio de venta no puede ser negativo.");
        }

        return new Product
        {
            Id = Guid.NewGuid(),
            Name = Guard.RequiredText(name, "product.name_required", "name"),
            UnitPrice = unitPrice,
            Description = Normalize(description),
            IsActive = true,
        };
    }

    public void Update(string name, Money unitPrice, string? description = null)
    {
        if (unitPrice.IsNegative)
        {
            throw new DomainValidationException(
                "product.price_negative",
                "El precio de venta no puede ser negativo.");
        }

        Name = Guard.RequiredText(name, "product.name_required", "name");
        UnitPrice = unitPrice;
        Description = Normalize(description);
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>
    /// Regla FASE 3.1: un producto inactivo no puede incorporarse a un pedido nuevo.
    /// Los pedidos existentes conservan sus snapshots aunque el producto se desactive después (§5.2).
    /// </summary>
    public void EnsureUsableForNewOrder()
    {
        if (!IsActive)
        {
            throw new OrderRuleException(
                "product.inactive",
                $"El producto '{Name}' está inactivo y no puede usarse en pedidos nuevos.");
        }
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
