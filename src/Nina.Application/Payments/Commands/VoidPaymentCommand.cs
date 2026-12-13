using Mediator;
using Nina.Application.Common.Validation;
using Nina.Application.Payments.Dtos;

namespace Nina.Application.Payments.Commands;

/// <summary>
/// Anulación de un pago incorrecto (§10.1, §5.4): requiere motivo, usuario y fecha UTC
/// (los aportan el comando y el reloj). El dominio rechaza anular pagos ya anulados o con
/// devoluciones (§18.5). La anulación no borra filas: solo deja de contar en los cobros.
/// </summary>
public sealed record VoidPaymentCommand(
    Guid PaymentId,
    string Reason) : ICommand<PaymentDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredId(PaymentId, "payment.id_required", nameof(PaymentId));
        return errors;
    }
}
