using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Paging;
using Nina.Application.Common.Validation;

namespace Nina.Application.Reports.Queries;

/// <summary>
/// Informe de devoluciones por <c>refunded_at</c> en el rango <c>[from, to)</c> (§10.1).
/// </summary>
public sealed record GetRefundsReportQuery(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    Guid? PaymentId = null,
    Guid? OrderId = null,
    string? Sort = null,
    bool Descending = false,
    int Page = 1,
    int PageSize = PagingDefaults.DefaultPageSize) : IQuery<PagedResult<RefundReportRow>>, IValidatable
{
    internal static readonly string[] AllowedSorts = ["refundedAt", "amount"];

    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.DateRange(FromUtc, ToUtc);
        errors.PageRange(Page, PageSize);
        errors.OneOf(Sort, AllowedSorts, "list.sort_invalid", nameof(Sort));

        if (PaymentId == Guid.Empty)
        {
            errors.Add(new ValidationError("payment.id_required", "El identificador de pago no puede ser vacío.", nameof(PaymentId)));
        }

        if (OrderId == Guid.Empty)
        {
            errors.Add(new ValidationError("order.id_required", "El identificador de pedido no puede ser vacío.", nameof(OrderId)));
        }

        return errors;
    }
}
