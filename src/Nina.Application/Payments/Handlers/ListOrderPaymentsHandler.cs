using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Validation;
using Nina.Application.Payments.Dtos;
using Nina.Application.Payments.Queries;

namespace Nina.Application.Payments.Handlers;

public sealed class ListOrderPaymentsHandler(IPaymentRepository payments)
    : IQueryHandler<ListOrderPaymentsQuery, IReadOnlyList<PaymentDto>>
{
    public async ValueTask<IReadOnlyList<PaymentDto>> Handle(
        ListOrderPaymentsQuery query,
        CancellationToken cancellationToken)
    {
        query.EnsureValid();

        var orderPayments = await payments.ListByOrderIdAsync(query.OrderId, cancellationToken);

        return orderPayments.Select(PaymentDto.From).ToList();
    }
}
