using Nina.Application.Auth.Dtos;
using Mediator;
using Nina.Application.Common.Validation;

namespace Nina.Application.Auth.Queries;

/// <summary>Consulta de usuario para autenticación (§11); no expone el hash de contraseña.</summary>
public sealed record GetUserByIdQuery(Guid UserId) : IQuery<UserDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredId(UserId, "user.id_required", nameof(UserId));
        return errors;
    }
}
