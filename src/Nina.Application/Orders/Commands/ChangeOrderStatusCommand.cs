using Mediator;
using Nina.Application.Common.Validation;
using Nina.Application.Orders.Dtos;
using Nina.Domain.Orders;

namespace Nina.Application.Orders.Commands;

/// <summary>
/// Cambio de estado mediante la máquina de estados del dominio (§5.3): una transición
/// no autorizada es error de negocio (InvalidOrderTransitionException). El motivo es
/// obligatorio solo en la cancelación, lo decide el dominio.
/// </summary>
public sealed record ChangeOrderStatusCommand(
    Guid OrderId,
    OrderStatus ToStatus,
    string? Reason) : ICommand<OrderDetailDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredId(OrderId, "order.id_required", nameof(OrderId));
        return errors;
    }
}
