using Mediator;
using Nina.Application.Clients.Dtos;
using Nina.Application.Common.Validation;

namespace Nina.Application.Clients.Queries;

public sealed record GetClientByIdQuery(Guid ClientId) : IQuery<ClientDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredId(ClientId, "client.id_required", nameof(ClientId));
        return errors;
    }
}
