using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Paging;
using Nina.Application.Common.Validation;
using Nina.Domain.Orders;

namespace Nina.Application.Reports.Queries;

/// <summary>
/// Informe de pedidos por <c>registered_at</c> en el rango <c>[from, to)</c> (§10.1),
/// con filtros de estado, cliente y búsqueda, paginado (§12.1).
/// </summary>
public sealed record GetOrdersReportQuery(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    OrderStatus? Status = null,
    PaymentStatus? PaymentStatus = null,
    Guid? ClientId = null,
    string? Search = null,
    string? Sort = null,
    bool Descending = false,
    int Page = 1,
    int PageSize = PagingDefaults.DefaultPageSize) : IQuery<PagedResult<OrderReportRow>>, IValidatable
{
    internal static readonly string[] AllowedSorts = ["registeredAt", "orderNumber", "total"];

    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.DateRange(FromUtc, ToUtc);
        errors.PageRange(Page, PageSize);
        errors.OneOf(Sort, AllowedSorts, "list.sort_invalid", nameof(Sort));

        if (ClientId == Guid.Empty)
        {
            errors.Add(new ValidationError("client.id_required", "El identificador de cliente no puede ser vacío.", nameof(ClientId)));
        }

        return errors;
    }
}
