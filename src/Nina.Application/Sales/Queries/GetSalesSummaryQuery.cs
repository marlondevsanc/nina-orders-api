using Mediator;
using Nina.Application.Common.Reporting;
using Nina.Application.Common.Validation;
using Nina.Application.Sales.Dtos;

namespace Nina.Application.Sales.Queries;

/// <summary>
/// Resumen de ventas del rango <c>[from, to)</c> interpretado ya en UTC
/// (el borde de la API convierte desde America/Managua, §12.1).
/// <c>Basis</c> aplica D-06: selección de la serie de ventas
/// (<c>registered</c> por defecto, <c>delivered</c> opcional).
/// </summary>
public sealed record GetSalesSummaryQuery(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    SalesBasis Basis = SalesBasis.Registered) : IQuery<SalesSummaryDto>, IValidatable
{
    public IReadOnlyList<ValidationError> Validate()
    {
        var errors = new List<ValidationError>();
        errors.DateRange(FromUtc, ToUtc);
        errors.DefinedEnum(Basis, "filter.basis_invalid", nameof(Basis));
        return errors;
    }
}
