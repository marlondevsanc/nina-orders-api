using Nina.Application.Auth.Dtos;
using Mediator;
using Nina.Application.Common.Validation;

namespace Nina.Application.Auth.Commands;

/// <summary>
/// Inicio de sesión (§11). No emite token: la emisión JWT y la renovación de sesión
/// pertenecen a FASE 6 y la renovación depende de la decisión D-11, todavía pendiente.
/// </summary>
public sealed record LoginCommand(string Username, string Password)
    : ICommand<AuthenticatedUserDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredText(Username, "auth.username_required", nameof(Username));
        errors.RequiredText(Password, "auth.password_required", nameof(Password));
        return errors;
    }
}
