using Mediator;
using Nina.Application.Common.Paging;
using Nina.Application.Common.Validation;
using Nina.Application.Orders.Dtos;
using Nina.Domain.Orders;

namespace Nina.Application.Orders.Queries;

/// <summary>
/// Listado paginado de pedidos con filtros de estado, cliente, búsqueda y rango de
/// <c>registered_at</c> (§12.1). El rango es semiabierto <c>[from, to)</c> en UTC.
/// </summary>
public sealed record ListOrdersQuery(
    OrderStatus? Status = null,
    PaymentStatus? PaymentStatus = null,
    Guid? ClientId = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    string? Search = null,
    string? Sort = null,
    bool Descending = false,
    int Page = 1,
    int PageSize = PagingDefaults.DefaultPageSize) : IQuery<PagedResult<OrderListItemDto>>, IValidatable
{
    internal static readonly string[] AllowedSorts = ["registeredAt", "orderNumber", "total"];

    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.PageRange(Page, PageSize);
        errors.OneOf(Sort, AllowedSorts, "list.sort_invalid", nameof(Sort));
        errors.OptionalDateRange(From, To);

        if (ClientId == Guid.Empty)
        {
            errors.Add(new ValidationError("client.id_required", "El identificador de cliente no puede ser vacío.", nameof(ClientId)));
        }

        return errors;
    }
}
