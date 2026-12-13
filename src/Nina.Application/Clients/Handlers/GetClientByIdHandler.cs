using Nina.Application.Common.Validation;
using Nina.Application.Clients.Queries;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Clients.Dtos;
using Nina.Application.Common.Exceptions;

namespace Nina.Application.Clients.Handlers;

public sealed class GetClientByIdHandler(IClientRepository clients)
    : IQueryHandler<GetClientByIdQuery, ClientDto>
{
    public async ValueTask<ClientDto> Handle(GetClientByIdQuery query, CancellationToken cancellationToken)
    {
        query.EnsureValid();

        var client = await clients.GetByIdAsync(query.ClientId, cancellationToken)
            ?? throw new NotFoundException("client.not_found", $"No existe el cliente {query.ClientId}.");

        return ClientDto.From(client);
    }
}
