using Mediator;
using Nina.Application.Clients.Dtos;
using Nina.Application.Common.Paging;
using Nina.Application.Common.Validation;

namespace Nina.Application.Clients.Queries;

/// <summary>Listado paginado de clientes con búsqueda y filtro de activos (§12.1).</summary>
public sealed record ListClientsQuery(
    string? Search = null,
    bool? IsActive = null,
    string? Sort = null,
    bool Descending = false,
    int Page = 1,
    int PageSize = PagingDefaults.DefaultPageSize) : IQuery<PagedResult<ClientDto>>, IValidatable
{
    internal static readonly string[] AllowedSorts = ["name", "phone"];

    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.PageRange(Page, PageSize);
        errors.OneOf(Sort, AllowedSorts, "list.sort_invalid", nameof(Sort));
        return errors;
    }
}
