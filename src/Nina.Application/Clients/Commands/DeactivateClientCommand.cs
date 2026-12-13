using Nina.Application.Clients.Dtos;
using Mediator;
using Nina.Application.Common.Validation;

namespace Nina.Application.Clients.Commands;

/// <summary>Desactivación lógica (§7.2): sin borrado físico; un cliente inactivo no entra en pedidos nuevos (§5.2).</summary>
public sealed record DeactivateClientCommand(Guid ClientId) : ICommand<ClientDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredId(ClientId, "client.id_required", nameof(ClientId));
        return errors;
    }
}
