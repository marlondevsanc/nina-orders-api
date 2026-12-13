using Mediator;
using Nina.Application.Common.Validation;
using Nina.Application.Products.Dtos;

namespace Nina.Application.Products.Queries;

public sealed record GetProductByIdQuery(Guid ProductId) : IQuery<ProductDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredId(ProductId, "product.id_required", nameof(ProductId));
        return errors;
    }
}
