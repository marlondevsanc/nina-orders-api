using Nina.Domain.Payments;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Exceptions;
using Nina.Application.Common.Time;
using Nina.Application.Common.Validation;
using Nina.Application.Orders.Commands;
using Nina.Application.Orders.Dtos;
using Nina.Domain.Orders;

namespace Nina.Application.Orders.Handlers;

/// <summary>
/// Crea el pedido en UNA sola transacción: cliente y productos se cargan primero,
/// el número de pedido sale de la secuencia (D-07) y el agregado valida sus invariantes.
/// Los productos inactivos los rechaza el dominio (FASE 3.1) antes de instanciar el pedido.
/// </summary>
public sealed class CreateOrderHandler(
    IOrderRepository orders,
    IClientRepository clients,
    IProductRepository products,
    IDateTime clock,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork)
    : ICommandHandler<CreateOrderCommand, OrderDetailDto>
{
    public async ValueTask<OrderDetailDto> Handle(CreateOrderCommand command, CancellationToken cancellationToken)
    {
        command.EnsureValid();

        var client = await clients.GetByIdAsync(command.ClientId, cancellationToken)
            ?? throw new NotFoundException("client.not_found", $"No existe el cliente {command.ClientId}.");

        var productIds = command.Lines.Select(line => line.ProductId).Distinct().ToList();
        var loaded = await products.GetByIdsAsync(productIds, cancellationToken);

        var missing = productIds.Where(id => !loaded.ContainsKey(id)).ToList();
        if (missing.Count > 0)
        {
            throw new NotFoundException(
                "product.not_found",
                $"No existen los productos: {string.Join(", ", missing)}.");
        }

        var now = clock.UtcNow;
        var sequence = await orders.GetNextOrderNumberSequenceAsync(cancellationToken);
        var orderNumber = OrderNumber.ForSequence(BusinessTimeZone.GetYear(now), sequence);

        var inputs = command.Lines.Select(line => new OrderLineInput(loaded[line.ProductId], line.Quantity));

        var order = Order.Create(
            orderNumber,
            client,
            command.DeliveryAddress,
            now,
            command.ScheduledDeliveryAt,
            currentUser.UserId,
            inputs);

        await orders.AddAsync(order, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return OrderDetailDto.From(order, Array.Empty<Payment>());
    }
}
