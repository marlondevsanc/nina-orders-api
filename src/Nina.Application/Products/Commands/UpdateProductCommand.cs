using Mediator;
using Nina.Application.Common.Validation;
using Nina.Application.Products.Dtos;

namespace Nina.Application.Products.Commands;

/// <summary>
/// Actualización de datos del producto. <c>IsActive</c> solo cambia con
/// <c>ActivateProductCommand</c>/<c>DeactivateProductCommand</c> (§7.2).
/// </summary>
public sealed record UpdateProductCommand(
    Guid ProductId,
    string Name,
    decimal UnitPrice,
    string? Description) : ICommand<ProductDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredId(ProductId, "product.id_required", nameof(ProductId));
        return errors;
    }
}
