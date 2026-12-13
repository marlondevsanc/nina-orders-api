using Mediator;
using Nina.Application.Common.Validation;
using Nina.Application.Products.Dtos;

namespace Nina.Application.Products.Commands;

/// <summary>Desactivación lógica (§7.2): el producto deja de poder entrar en pedidos nuevos (FASE 3.1).</summary>
public sealed record DeactivateProductCommand(Guid ProductId) : ICommand<ProductDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredId(ProductId, "product.id_required", nameof(ProductId));
        return errors;
    }
}
