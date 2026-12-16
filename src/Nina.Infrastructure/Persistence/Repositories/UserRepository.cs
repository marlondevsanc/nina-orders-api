using Microsoft.EntityFrameworkCore;
using Nina.Application.Abstractions;
using Nina.Domain.Users;

namespace Nina.Infrastructure.Persistence.Repositories;

public sealed class UserRepository(NinaDbContext context) : IUserRepository
{
    public Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default) =>
        context.Users.FirstOrDefaultAsync(user => user.Username == username, cancellationToken);

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Users.FirstOrDefaultAsync(user => user.Id == id, cancellationToken);
}
