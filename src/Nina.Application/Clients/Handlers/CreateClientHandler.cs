using Nina.Domain.Clients;
using Nina.Application.Clients.Commands;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Clients.Dtos;
using Nina.Application.Common.Exceptions;

namespace Nina.Application.Clients.Commands;

public sealed class CreateClientHandler(IClientRepository clients, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateClientCommand, ClientDto>
{
    public async ValueTask<ClientDto> Handle(CreateClientCommand command, CancellationToken cancellationToken)
    {
        var client = Client.Create(command.Name, command.Phone, command.Address, command.Notes);

        await clients.AddAsync(client, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ClientDto.From(client);
    }
}
