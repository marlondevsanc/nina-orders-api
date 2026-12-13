using Mediator;
using Nina.Application.Common.Validation;
using Nina.Application.Payments.Dtos;

namespace Nina.Application.Payments.Queries;

/// <summary>Devoluciones de un pago (hijos del agregado Payment, §6.1).</summary>
public sealed record ListPaymentRefundsQuery(Guid PaymentId) : IQuery<IReadOnlyList<RefundDto>>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredId(PaymentId, "payment.id_required", nameof(PaymentId));
        return errors;
    }
}
