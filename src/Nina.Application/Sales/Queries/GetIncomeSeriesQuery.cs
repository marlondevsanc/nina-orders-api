using Mediator;
using Nina.Application.Common.Reporting;
using Nina.Application.Common.Validation;
using Nina.Application.Sales.Dtos;

namespace Nina.Application.Sales.Queries;

/// <summary>
/// Serie de ingresos por día, semana ISO o mes en el rango <c>[from, to)</c>.
/// <c>Basis</c> aplica D-06 (default <c>registered</c>).
/// </summary>
public sealed record GetIncomeSeriesQuery(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    PeriodGranularity Granularity = PeriodGranularity.Day,
    SalesBasis Basis = SalesBasis.Registered) : IQuery<IReadOnlyList<IncomeSeriesDto>>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.DateRange(FromUtc, ToUtc);
        errors.DefinedEnum(Granularity, "filter.granularity_invalid", nameof(Granularity));
        errors.DefinedEnum(Basis, "filter.basis_invalid", nameof(Basis));
        return errors;
    }
}
