using Mediator;
using Nina.Application.Common.Validation;
using Nina.Application.Payments.Dtos;

namespace Nina.Application.Payments.Commands;

/// <summary>
/// Devolución parcial de un pago (§10.1, §5.4): motivo obligatorio; el dominio exige que
/// el acumulado no supere el importe del pago (D-16(i), §18.4) y solo permite devoluciones
/// sobre pagos activos. Está permitida en pedidos activos y cancelados (D-16(ii)).
/// </summary>
public sealed record RegisterRefundCommand(
    Guid PaymentId,
    decimal Amount,
    string Reason) : ICommand<RefundDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredId(PaymentId, "payment.id_required", nameof(PaymentId));
        return errors;
    }
}
