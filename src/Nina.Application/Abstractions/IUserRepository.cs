using Nina.Domain.Users;

namespace Nina.Application.Abstractions;

/// <summary>Contrato de consulta de usuarios para autenticación (§11).</summary>
public interface IUserRepository
{
    Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default);

    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
