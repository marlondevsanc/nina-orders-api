using Nina.Application.Clients.Dtos;
using Mediator;
using Nina.Application.Common.Validation;

namespace Nina.Application.Clients.Commands;

/// <summary>
/// Actualización de datos del cliente. Solo se actualizan sus campos editables:
/// <c>IsActive</c> se cambia exclusivamente con <c>DeactivateClientCommand</c> (§7.2).
/// </summary>
public sealed record UpdateClientCommand(
    Guid ClientId,
    string Name,
    string Phone,
    string? Address,
    string? Notes) : ICommand<ClientDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredId(ClientId, "client.id_required", nameof(ClientId));
        return errors;
    }
}
