using Microsoft.EntityFrameworkCore;
using Nina.Application.Abstractions;
using Nina.Application.Common.Paging;
using Nina.Domain.Clients;

namespace Nina.Infrastructure.Persistence.Repositories;

public sealed class ClientRepository(NinaDbContext context) : IClientRepository
{
    public Task<Client?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Clients.FirstOrDefaultAsync(client => client.Id == id, cancellationToken);

    public async Task AddAsync(Client client, CancellationToken cancellationToken = default) =>
        await context.Clients.AddAsync(client, cancellationToken);

    public async Task<PagedResult<Client>> ListAsync(
        ClientListFilter filter,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Client> query = context.Clients.AsNoTracking();

        if (filter.IsActive.HasValue)
        {
            query = query.Where(client => client.IsActive == filter.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var pattern = LikePattern.Contains(filter.Search);
            query = query.Where(client =>
                EF.Functions.ILike(client.Name, pattern, "\\") ||
                EF.Functions.ILike(client.Phone, pattern, "\\"));
        }

        var descending = filter.Descending;
        IOrderedQueryable<Client> ordered = filter.Sort?.ToLowerInvariant() switch
        {
            "phone" => descending
                ? query.OrderByDescending(client => client.Phone)
                : query.OrderBy(client => client.Phone),
            _ => descending
                ? query.OrderByDescending(client => client.Name)
                : query.OrderBy(client => client.Name),
        };

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await ordered
            .ThenBy(client => client.Id)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<Client>(items, filter.Page, filter.PageSize, totalCount);
    }
}
