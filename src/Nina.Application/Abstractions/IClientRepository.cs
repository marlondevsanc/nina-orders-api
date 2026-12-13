using Nina.Application.Common.Paging;
using Nina.Domain.Clients;

namespace Nina.Application.Abstractions;

/// <summary>Contrato de persistencia del agregado Client (sin implementación en FASE 4).</summary>
public interface IClientRepository
{
    Task<Client?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task AddAsync(Client client, CancellationToken cancellationToken = default);

    Task<PagedResult<Client>> ListAsync(ClientListFilter filter, CancellationToken cancellationToken = default);
}

/// <summary>Filtro de listado de clientes (§12.1).</summary>
public sealed record ClientListFilter(
    string? Search,
    bool? IsActive,
    string? Sort,
    bool Descending,
    int Page,
    int PageSize);
