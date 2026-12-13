namespace Nina.Application.Auth;

/// <summary>
/// Puerto de verificación de contraseñas (FASE 1 §10.2). La implementación con
/// <c>PasswordHasher&lt;TUser&gt;</c> (PBKDF2) vive en Infrastructure/FASE 6;
/// Application solo consume <see cref="Verify"/> para el inicio de sesión.
/// </summary>
public interface IPasswordHasher
{
    bool Verify(string password, string passwordHash);
}
