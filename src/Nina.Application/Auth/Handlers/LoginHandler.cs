using Nina.Application.Common.Validation;
using Nina.Application.Auth.Commands;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Auth.Dtos;
using Nina.Application.Common.Exceptions;

namespace Nina.Application.Auth.Handlers;

/// <summary>
/// Verifica credenciales contra el agregado User. Un usuario desconocido y una contraseña
/// incorrecta producen el mismo error (no se enumera si el usuario existe).
/// </summary>
public sealed class LoginHandler(IUserRepository users, IPasswordHasher passwordHasher)
    : ICommandHandler<LoginCommand, AuthenticatedUserDto>
{
    public async ValueTask<AuthenticatedUserDto> Handle(LoginCommand command, CancellationToken cancellationToken)
    {
        command.EnsureValid();

        var username = command.Username.Trim();
        var user = await users.GetByUsernameAsync(username, cancellationToken);

        if (user is null || !passwordHasher.Verify(command.Password, user.PasswordHash))
        {
            throw new AuthenticationException(
                "auth.invalid_credentials",
                "Usuario o contraseña incorrectos.");
        }

        if (!user.IsActive)
        {
            throw new AuthenticationException(
                "auth.user_inactive",
                "El usuario está inactivo.");
        }

        return AuthenticatedUserDto.From(user);
    }
}
