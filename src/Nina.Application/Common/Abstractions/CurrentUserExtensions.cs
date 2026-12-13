using Nina.Application.Common.Exceptions;
using Nina.Domain.Users;

namespace Nina.Application.Common.Abstractions;

/// <summary>
/// Guardas de autorización de Application (D-17: anulaciones y devoluciones requieren
/// rol <c>Admin</c>). No implementan JWT ni middleware: solo interpretan el contrato
/// <see cref="ICurrentUser"/> que FASE 6 rellena desde el token.
/// </summary>
public static class CurrentUserExtensions
{
    /// <summary>
    /// Exige usuario autenticado con rol <c>Admin</c> (D-17). Sin sesión →
    /// <see cref="AuthenticationException"/> (401); sesión sin el rol →
    /// <see cref="AuthorizationException"/> (403).
    /// </summary>
    public static void EnsureAdmin(this ICurrentUser currentUser)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId == Guid.Empty)
        {
            throw new AuthenticationException(
                "auth.unauthenticated",
                "La operación requiere un usuario autenticado.");
        }

        if (currentUser.Role != UserRole.Admin)
        {
            throw new AuthorizationException(
                "auth.forbidden",
                "La operación requiere el rol Admin.");
        }
    }
}
