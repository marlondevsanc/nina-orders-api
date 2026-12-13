using Nina.Application.Common.Validation;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Paging;
using Nina.Application.Reports.Queries;

namespace Nina.Application.Reports.Handlers;

/// <summary>Informe de devoluciones. Exige rol <c>Admin</c> (§12.3 de FASE 1).</summary>
public sealed class GetRefundsReportHandler(IReportQueries reports, ICurrentUser currentUser)
    : IQueryHandler<GetRefundsReportQuery, PagedResult<RefundReportRow>>
{
    public async ValueTask<PagedResult<RefundReportRow>> Handle(
        GetRefundsReportQuery query,
        CancellationToken cancellationToken)
    {
        currentUser.EnsureAdmin();
        query.EnsureValid();

        var filter = new RefundReportFilter(
            query.FromUtc,
            query.ToUtc,
            query.PaymentId,
            query.OrderId,
            query.Sort,
            query.Descending,
            query.Page,
            query.PageSize);

        return await reports.GetRefundsAsync(filter, cancellationToken);
    }
}
