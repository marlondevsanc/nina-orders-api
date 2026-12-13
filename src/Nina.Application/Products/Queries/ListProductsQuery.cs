using Mediator;
using Nina.Application.Common.Paging;
using Nina.Application.Common.Validation;
using Nina.Application.Products.Dtos;

namespace Nina.Application.Products.Queries;

/// <summary>Listado paginado de productos con búsqueda y filtro de activos (§12.1).</summary>
public sealed record ListProductsQuery(
    string? Search = null,
    bool? IsActive = null,
    string? Sort = null,
    bool Descending = false,
    int Page = 1,
    int PageSize = PagingDefaults.DefaultPageSize) : IQuery<PagedResult<ProductDto>>, IValidatable
{
    internal static readonly string[] AllowedSorts = ["name", "unitPrice"];

    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.PageRange(Page, PageSize);
        errors.OneOf(Sort, AllowedSorts, "list.sort_invalid", nameof(Sort));
        return errors;
    }
}
