using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Paging;
using Nina.Application.Common.Validation;
using Nina.Domain.Payments;

namespace Nina.Application.Reports.Queries;

/// <summary>
/// Informe de pagos por <c>paid_at</c> en el rango <c>[from, to)</c> (§10.1):
/// nunca se filtra con la fecha del pedido ni la de la devolución.
/// </summary>
public sealed record GetPaymentsReportQuery(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    PaymentMethod? Method = null,
    Guid? OrderId = null,
    string? Sort = null,
    bool Descending = false,
    int Page = 1,
    int PageSize = PagingDefaults.DefaultPageSize) : IQuery<PagedResult<PaymentReportRow>>, IValidatable
{
    internal static readonly string[] AllowedSorts = ["paidAt", "amount"];

    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.DateRange(FromUtc, ToUtc);
        errors.PageRange(Page, PageSize);
        errors.OneOf(Sort, AllowedSorts, "list.sort_invalid", nameof(Sort));

        if (OrderId == Guid.Empty)
        {
            errors.Add(new ValidationError("order.id_required", "El identificador de pedido no puede ser vacío.", nameof(OrderId)));
        }

        return errors;
    }
}
