using Nina.Application.Abstractions;

namespace Nina.Application.Common.Reporting;

/// <summary>Granularidad de los informes por período (FASE 1 §10.2).</summary>
public enum PeriodGranularity
{
    Day = 0,
    Week = 1,
    Month = 2,
}

/// <summary>Fila diaria agregada a un período (semana ISO con inicio el lunes; mes desde el día 1).</summary>
public sealed record AggregatedSalesRow(
    DateOnly Period,
    int OrdersRegistered,
    decimal OrdersRegisteredTotal,
    int OrdersDelivered,
    decimal OrdersDeliveredTotal,
    decimal GrossCollections,
    decimal Refunds)
{
    public decimal NetIncome => GrossCollections - Refunds;
}

/// <summary>
/// Agregación de las filas diarias de ventas por período (FASE 1 §10.2, estrategia
/// Day/Week/Month implementada como una única función: no hay comportamiento variable
/// que justifique una jerarquía de estrategias).
/// </summary>
public static class ReportPeriodAggregator
{
    public static IReadOnlyList<AggregatedSalesRow> Aggregate(
        IReadOnlyList<DailySalesRow> rows,
        PeriodGranularity granularity)
    {
        IEnumerable<IGrouping<DateOnly, DailySalesRow>> groups = granularity switch
        {
            PeriodGranularity.Day => rows.GroupBy(row => row.Date),
            PeriodGranularity.Week => rows.GroupBy(row => WeekStart(row.Date)),
            PeriodGranularity.Month => rows.GroupBy(row => new DateOnly(row.Date.Year, row.Date.Month, 1)),
            _ => throw new ArgumentOutOfRangeException(nameof(granularity), granularity, "Granularidad inválida."),
        };

        return groups
            .OrderBy(group => group.Key)
            .Select(group => new AggregatedSalesRow(
                group.Key,
                group.Sum(row => row.OrdersRegistered),
                group.Sum(row => row.OrdersRegisteredTotal),
                group.Sum(row => row.OrdersDelivered),
                group.Sum(row => row.OrdersDeliveredTotal),
                group.Sum(row => row.GrossCollections),
                group.Sum(row => row.Refunds)))
            .ToList();
    }

    /// <summary>Inicio de semana ISO: lunes (0 = lunes en el cómputo ajustado).</summary>
    private static DateOnly WeekStart(DateOnly date)
    {
        var offset = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-offset);
    }
}
