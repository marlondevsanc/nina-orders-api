using Microsoft.EntityFrameworkCore;
using Nina.Application.Abstractions;
using Nina.Application.Common.Paging;
using Nina.Domain.Products;

namespace Nina.Infrastructure.Persistence.Repositories;

public sealed class ProductRepository(NinaDbContext context) : IProductRepository
{
    public Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Products.FirstOrDefaultAsync(product => product.Id == id, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, Product>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, Product>();
        }

        var distinctIds = ids.Distinct().ToList();
        var products = await context.Products
            .Where(product => distinctIds.Contains(product.Id))
            .ToListAsync(cancellationToken);

        return products.ToDictionary(product => product.Id);
    }

    public async Task AddAsync(Product product, CancellationToken cancellationToken = default) =>
        await context.Products.AddAsync(product, cancellationToken);

    public async Task<PagedResult<Product>> ListAsync(
        ProductListFilter filter,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Product> query = context.Products.AsNoTracking();

        if (filter.IsActive.HasValue)
        {
            query = query.Where(product => product.IsActive == filter.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var pattern = LikePattern.Contains(filter.Search);
            query = query.Where(product => EF.Functions.ILike(product.Name, pattern, "\\"));
        }

        var descending = filter.Descending;
        IOrderedQueryable<Product> ordered = filter.Sort?.ToLowerInvariant() switch
        {
            "unitprice" => descending
                ? query.OrderByDescending(product => product.UnitPrice)
                : query.OrderBy(product => product.UnitPrice),
            _ => descending
                ? query.OrderByDescending(product => product.Name)
                : query.OrderBy(product => product.Name),
        };

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await ordered
            .ThenBy(product => product.Id)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<Product>(items, filter.Page, filter.PageSize, totalCount);
    }
}
