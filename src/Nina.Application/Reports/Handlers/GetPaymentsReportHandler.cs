using Nina.Application.Common.Validation;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Paging;
using Nina.Application.Reports.Queries;

namespace Nina.Application.Reports.Handlers;

/// <summary>Informe de pagos. Exige rol <c>Admin</c> (§12.3 de FASE 1).</summary>
public sealed class GetPaymentsReportHandler(IReportQueries reports, ICurrentUser currentUser)
    : IQueryHandler<GetPaymentsReportQuery, PagedResult<PaymentReportRow>>
{
    public async ValueTask<PagedResult<PaymentReportRow>> Handle(
        GetPaymentsReportQuery query,
        CancellationToken cancellationToken)
    {
        currentUser.EnsureAdmin();
        query.EnsureValid();

        var filter = new PaymentReportFilter(
            query.FromUtc,
            query.ToUtc,
            query.Method,
            query.OrderId,
            query.Sort,
            query.Descending,
            query.Page,
            query.PageSize);

        return await reports.GetPaymentsAsync(filter, cancellationToken);
    }
}
