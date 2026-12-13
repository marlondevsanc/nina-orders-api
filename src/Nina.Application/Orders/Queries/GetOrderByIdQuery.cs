using Mediator;
using Nina.Application.Common.Validation;
using Nina.Application.Orders.Dtos;

namespace Nina.Application.Orders.Queries;

public sealed record GetOrderByIdQuery(Guid OrderId) : IQuery<OrderDetailDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredId(OrderId, "order.id_required", nameof(OrderId));
        return errors;
    }
}
