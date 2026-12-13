using Nina.Domain.Users;

namespace Nina.Application.Auth.Dtos;

/// <summary>Identidad devuelta por el inicio de sesión (sin token: FASE 6).</summary>
public sealed record AuthenticatedUserDto(Guid UserId, string Name, string Username, UserRole Role)
{
    public static AuthenticatedUserDto From(User user) =>
        new(user.Id, user.Name, user.Username, user.Role);
}

/// <summary>Usuario sin datos sensibles (el hash de contraseña nunca sale de Application).</summary>
public sealed record UserDto(Guid UserId, string Name, string Username, UserRole Role, bool IsActive)
{
    public static UserDto From(User user) =>
        new(user.Id, user.Name, user.Username, user.Role, user.IsActive);
}
