using Nina.Application.Products.Queries;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Exceptions;
using Nina.Application.Common.Validation;
using Nina.Application.Products.Dtos;

namespace Nina.Application.Products.Handlers;

public sealed class GetProductByIdHandler(IProductRepository products)
    : IQueryHandler<GetProductByIdQuery, ProductDto>
{
    public async ValueTask<ProductDto> Handle(GetProductByIdQuery query, CancellationToken cancellationToken)
    {
        query.EnsureValid();

        var product = await products.GetByIdAsync(query.ProductId, cancellationToken)
            ?? throw new NotFoundException("product.not_found", $"No existe el producto {query.ProductId}.");

        return ProductDto.From(product);
    }
}
