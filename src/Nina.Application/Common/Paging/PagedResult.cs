namespace Nina.Application.Common.Paging;

/// <summary>Estructura de paginación de la FASE 1 §12.1: items, page, pageSize, totalCount, totalPages.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages =>
        PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

/// <summary>
/// Límites de entrada de paginación. Son restricciones de formato de la capa de consulta
/// (no reglas de negocio): el dominio no interviene en la paginación.
/// </summary>
public static class PagingDefaults
{
    public const int DefaultPageSize = 20;

    public const int MaxPageSize = 100;
}
