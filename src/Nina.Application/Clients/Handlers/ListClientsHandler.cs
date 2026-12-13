using Nina.Application.Common.Validation;
using Nina.Application.Clients.Queries;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Clients.Dtos;
using Nina.Application.Common.Paging;

namespace Nina.Application.Clients.Handlers;

public sealed class ListClientsHandler(IClientRepository clients)
    : IQueryHandler<ListClientsQuery, PagedResult<ClientDto>>
{
    public async ValueTask<PagedResult<ClientDto>> Handle(ListClientsQuery query, CancellationToken cancellationToken)
    {
        query.EnsureValid();

        var filter = new ClientListFilter(
            query.Search,
            query.IsActive,
            query.Sort,
            query.Descending,
            query.Page,
            query.PageSize);

        var result = await clients.ListAsync(filter, cancellationToken);

        return new PagedResult<ClientDto>(
            result.Items.Select(ClientDto.From).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }
}
