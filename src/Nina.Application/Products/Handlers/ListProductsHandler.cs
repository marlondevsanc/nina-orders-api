using Nina.Application.Common.Validation;
using Nina.Application.Products.Queries;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Paging;
using Nina.Application.Products.Dtos;

namespace Nina.Application.Products.Handlers;

public sealed class ListProductsHandler(IProductRepository products)
    : IQueryHandler<ListProductsQuery, PagedResult<ProductDto>>
{
    public async ValueTask<PagedResult<ProductDto>> Handle(ListProductsQuery query, CancellationToken cancellationToken)
    {
        query.EnsureValid();

        var filter = new ProductListFilter(
            query.Search,
            query.IsActive,
            query.Sort,
            query.Descending,
            query.Page,
            query.PageSize);

        var result = await products.ListAsync(filter, cancellationToken);

        return new PagedResult<ProductDto>(
            result.Items.Select(ProductDto.From).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }
}
