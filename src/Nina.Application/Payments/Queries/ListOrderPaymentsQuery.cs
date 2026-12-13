using Mediator;
using Nina.Application.Common.Validation;
using Nina.Application.Payments.Dtos;

namespace Nina.Application.Payments.Queries;

/// <summary>Pagos de un pedido (agregado Payment, no del agregado Order).</summary>
public sealed record ListOrderPaymentsQuery(Guid OrderId) : IQuery<IReadOnlyList<PaymentDto>>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredId(OrderId, "order.id_required", nameof(OrderId));
        return errors;
    }
}
