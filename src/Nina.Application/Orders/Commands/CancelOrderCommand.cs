using Mediator;
using Nina.Application.Common.Validation;
using Nina.Application.Orders.Dtos;

namespace Nina.Application.Orders.Commands;

/// <summary>
/// Cancelación del pedido (§5.3, D-03): motivo obligatorio, no toca pagos y conserva
/// líneas, importes e historial. Es la transición hacia <c>Cancelado</c>.
/// </summary>
public sealed record CancelOrderCommand(
    Guid OrderId,
    string Reason) : ICommand<OrderDetailDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredId(OrderId, "order.id_required", nameof(OrderId));
        return errors;
    }
}
