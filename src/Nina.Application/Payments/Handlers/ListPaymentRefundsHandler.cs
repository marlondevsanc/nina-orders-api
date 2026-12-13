using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Exceptions;
using Nina.Application.Common.Validation;
using Nina.Application.Payments.Dtos;
using Nina.Application.Payments.Queries;

namespace Nina.Application.Payments.Handlers;

public sealed class ListPaymentRefundsHandler(IPaymentRepository payments)
    : IQueryHandler<ListPaymentRefundsQuery, IReadOnlyList<RefundDto>>
{
    public async ValueTask<IReadOnlyList<RefundDto>> Handle(
        ListPaymentRefundsQuery query,
        CancellationToken cancellationToken)
    {
        query.EnsureValid();

        var payment = await payments.GetByIdAsync(query.PaymentId, cancellationToken)
            ?? throw new NotFoundException("payment.not_found", $"No existe el pago {query.PaymentId}.");

        return payment.Refunds.Select(RefundDto.From).ToList();
    }
}
