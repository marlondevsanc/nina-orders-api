using Nina.Application.Abstractions;

namespace Nina.Infrastructure.Persistence;

public sealed class UnitOfWork(NinaDbContext context) : IUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        context.SaveChangesAsync(cancellationToken);
}
