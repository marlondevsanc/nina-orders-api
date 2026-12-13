using Mediator;
using Nina.Domain.Products;

namespace Nina.Application.Products.Dtos;

/// <summary>DTO de producto (§10.1); <c>UnitPrice</c> sale como decimal con 2 decimales.</summary>
public sealed record ProductDto(
    Guid ProductId,
    string Name,
    string? Description,
    decimal UnitPrice,
    bool IsActive)
{
    public static ProductDto From(Product product) =>
        new(product.Id, product.Name, product.Description, product.UnitPrice.Amount, product.IsActive);
}
