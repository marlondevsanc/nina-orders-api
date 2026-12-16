using Nina.Application.Common.Abstractions;
using Nina.Domain.Users;

namespace Nina.Infrastructure.Auth;

/// <summary>
/// Usuario de la solicitud para la fase previa a la autenticación HTTP (FASE 6).
/// Por defecto es anónimo: nunca concede rol Admin ni identidad implícita.
/// FASE 6 reemplazará el origen de estos datos por el token autenticado.
/// </summary>
public sealed class CurrentUser : ICurrentUser
{
    public Guid UserId { get; private set; }

    public bool IsAuthenticated { get; private set; }

    public UserRole? Role { get; private set; }

    public void SignIn(Guid userId, UserRole role)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de usuario no puede ser vacío.", nameof(userId));
        }

        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role), role, "Rol de usuario inválido.");
        }

        UserId = userId;
        IsAuthenticated = true;
        Role = role;
    }

    public void SignOut()
    {
        UserId = Guid.Empty;
        IsAuthenticated = false;
        Role = null;
    }
}
