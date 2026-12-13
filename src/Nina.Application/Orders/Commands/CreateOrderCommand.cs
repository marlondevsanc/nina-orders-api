using Mediator;
using Nina.Application.Common.Validation;
using Nina.Application.Orders.Dtos;

namespace Nina.Application.Orders.Commands;

/// <summary>Producto y cantidad de una línea de pedido (el precio lo toma del producto vigente, §5.2).</summary>
public sealed record CreateOrderLineInput(Guid ProductId, int Quantity);

/// <summary>
/// Alta de pedido (§10.1). El total nunca se recibe: lo calcula el dominio (§5.1).
/// Los snapshots de cliente y producto se conservan aunque después cambien (§5.2).
/// </summary>
public sealed record CreateOrderCommand(
    Guid ClientId,
    string DeliveryAddress,
    DateTimeOffset? ScheduledDeliveryAt,
    IReadOnlyList<CreateOrderLineInput> Lines) : ICommand<OrderDetailDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredId(ClientId, "client.id_required", nameof(ClientId));

        if (Lines is null)
        {
            errors.Add(new ValidationError("order.lines_required", "El pedido debe tener al menos una línea.", nameof(Lines)));
        }
        else
        {
            for (var i = 0; i < Lines.Count; i++)
            {
                errors.RequiredId(Lines[i].ProductId, "order.line_product_id_required", $"{nameof(Lines)}[{i}].ProductId");
            }
        }

        return errors;
    }
}
