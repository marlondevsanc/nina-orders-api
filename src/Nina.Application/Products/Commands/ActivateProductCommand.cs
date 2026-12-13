using Mediator;
using Nina.Application.Common.Validation;
using Nina.Application.Products.Dtos;

namespace Nina.Application.Products.Commands;

/// <summary>Reactivación de producto (§7.2).</summary>
public sealed record ActivateProductCommand(Guid ProductId) : ICommand<ProductDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredId(ProductId, "product.id_required", nameof(ProductId));
        return errors;
    }
}
