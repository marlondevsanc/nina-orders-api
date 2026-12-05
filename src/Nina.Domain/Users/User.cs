using Nina.Domain.Common;

namespace Nina.Domain.Users;

/// <summary>
/// Usuario del sistema para autenticación y autorización (§6.1, §11).
/// <see cref="PasswordHash"/> es el hash producido por <c>PasswordHasher&lt;TUser&gt;</c> (PBKDF2, §11.2):
/// nunca se almacena ni acepta texto plano; el hashing y el login viven en la FASE 6.
/// </summary>
public class User
{
    private User()
    {
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Username { get; private set; } = string.Empty;

    public string PasswordHash { get; private set; } = string.Empty;

    public UserRole Role { get; private set; }

    public bool IsActive { get; private set; }

    public static User Create(string name, string username, string passwordHash, UserRole role)
    {
        return new User
        {
            Id = Guid.NewGuid(),
            Name = Guard.RequiredText(name, "user.name_required", "name"),
            Username = Guard.RequiredText(username, "user.username_required", "username"),
            PasswordHash = Guard.RequiredText(passwordHash, "user.password_hash_required", "passwordHash"),
            Role = ValidateRole(role),
            IsActive = true,
        };
    }

    public void UpdateName(string name)
    {
        Name = Guard.RequiredText(name, "user.name_required", "name");
    }

    public void UpdatePassword(string passwordHash)
    {
        PasswordHash = Guard.RequiredText(passwordHash, "user.password_hash_required", "passwordHash");
    }

    public void ChangeRole(UserRole role)
    {
        Role = ValidateRole(role);
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    private static UserRole ValidateRole(UserRole role)
    {
        if (!Enum.IsDefined(role))
        {
            throw new DomainValidationException("user.role_invalid", $"Rol inválido: {role}.");
        }

        return role;
    }
}
