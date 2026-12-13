using Nina.Application.Clients.Commands;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Clients.Dtos;
using Nina.Application.Common.Exceptions;
using Nina.Application.Common.Validation;

namespace Nina.Application.Clients.Handlers;

public sealed class UpdateClientHandler(IClientRepository clients, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateClientCommand, ClientDto>
{
    public async ValueTask<ClientDto> Handle(UpdateClientCommand command, CancellationToken cancellationToken)
    {
        command.EnsureValid();

        var client = await clients.GetByIdAsync(command.ClientId, cancellationToken)
            ?? throw new NotFoundException("client.not_found", $"No existe el cliente {command.ClientId}.");

        client.Update(command.Name, command.Phone, command.Address, command.Notes);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ClientDto.From(client);
    }
}
