using Mediator;
using Nina.Application.Common.Validation;
using Nina.Application.Dashboard.Dtos;

namespace Nina.Application.Dashboard.Queries;

/// <summary>
/// KPIs del día/período. El rango del día en America/Managua lo convierte el borde de la
/// API a UTC (§12.1); aquí se recibe ya convertido y semiabierto <c>[from, to)</c>.
/// </summary>
public sealed record GetDashboardSummaryQuery(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc) : IQuery<DashboardSummaryDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.DateRange(FromUtc, ToUtc);
        return errors;
    }
}
