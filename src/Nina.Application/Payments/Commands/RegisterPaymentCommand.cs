using Mediator;
using Nina.Application.Common.Validation;
using Nina.Application.Payments.Dtos;
using Nina.Domain.Payments;

namespace Nina.Application.Payments.Commands;

/// <summary>
/// Registro de un pago sobre un pedido (§10.1). Se permiten pagos parciales, múltiples y
/// sobrepagos (D-04): cada pago tiene su propio método de pago y el excedente lo calcula
/// el modelo financiero. Los invariantes (pedido cancelado, monto &gt; 0) los aplica el dominio.
/// </summary>
public sealed record RegisterPaymentCommand(
    Guid OrderId,
    decimal Amount,
    PaymentMethod Method,
    string? Reference) : ICommand<PaymentDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredId(OrderId, "order.id_required", nameof(OrderId));
        return errors;
    }
}
