using Nina.Application.Common.Paging;
using Nina.Domain.Products;

namespace Nina.Application.Abstractions;

/// <summary>Contrato de persistencia del agregado Product (sin implementación en FASE 4).</summary>
public interface IProductRepository
{
    Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Carga por lotes al crear un pedido; los ids inexistentes simplemente no vuelven.</summary>
    Task<IReadOnlyDictionary<Guid, Product>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task AddAsync(Product product, CancellationToken cancellationToken = default);

    Task<PagedResult<Product>> ListAsync(ProductListFilter filter, CancellationToken cancellationToken = default);
}

/// <summary>Filtro de listado de productos (§12.1).</summary>
public sealed record ProductListFilter(
    string? Search,
    bool? IsActive,
    string? Sort,
    bool Descending,
    int Page,
    int PageSize);
