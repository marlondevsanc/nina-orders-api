using Mediator;
using Nina.Application.Common.Reporting;
using Nina.Application.Common.Validation;

namespace Nina.Application.Reports.Queries;

/// <summary>
/// Informe de ventas por período con las métricas de §5.6 (§10.1).
/// <c>Basis</c> aplica D-06 (default <c>registered</c>).
/// </summary>
public sealed record GetSalesReportQuery(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    PeriodGranularity Granularity = PeriodGranularity.Day,
    SalesBasis Basis = SalesBasis.Registered) : IQuery<IReadOnlyList<SalesReportDto>>, IValidatable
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

/// <summary>
/// Fila del informe de ventas: periodo + series de pedidos registrados/entregados + cobros.
/// <see cref="SalesCount"/>/<see cref="SalesTotal"/> son las ventas del período según
/// <c>Basis</c> (D-06).
/// </summary>
public sealed record SalesReportDto(
    DateOnly Period,
    int OrdersRegistered,
    decimal OrdersRegisteredTotal,
    int OrdersDelivered,
    decimal OrdersDeliveredTotal,
    decimal GrossCollections,
    decimal Refunds,
    decimal NetIncome,
    SalesBasis Basis,
    int SalesCount,
    decimal SalesTotal);
