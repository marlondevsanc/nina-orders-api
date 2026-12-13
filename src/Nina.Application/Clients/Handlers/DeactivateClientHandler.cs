using Nina.Application.Clients.Commands;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Application.Clients.Dtos;
using Nina.Application.Common.Exceptions;
using Nina.Application.Common.Validation;

namespace Nina.Application.Clients.Handlers;

/// <summary>Baja de cliente (soft delete, D-13). Exige rol <c>Admin</c> (§12.2 de FASE 1).</summary>
public sealed class DeactivateClientHandler(
    IClientRepository clients,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork)
    : ICommandHandler<DeactivateClientCommand, ClientDto>
{
    public async ValueTask<ClientDto> Handle(DeactivateClientCommand command, CancellationToken cancellationToken)
    {
        currentUser.EnsureAdmin();
        command.EnsureValid();

        var client = await clients.GetByIdAsync(command.ClientId, cancellationToken)
            ?? throw new NotFoundException("client.not_found", $"No existe el cliente {command.ClientId}.");

        client.Deactivate();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ClientDto.From(client);
    }
}
