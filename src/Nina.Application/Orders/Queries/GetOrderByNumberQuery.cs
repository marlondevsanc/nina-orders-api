using Mediator;
using Nina.Application.Common.Validation;
using Nina.Application.Orders.Dtos;

namespace Nina.Application.Orders.Queries;

/// <summary>Consulta por el número visible (D-07, formato ORD-AAAA-NNNNNN): lo valida el parser del dominio.</summary>
public sealed record GetOrderByNumberQuery(string OrderNumber) : IQuery<OrderDetailDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.RequiredText(OrderNumber, "order.number_required", nameof(OrderNumber));
        return errors;
    }
}
