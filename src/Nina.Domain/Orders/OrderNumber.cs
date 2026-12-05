using System.Text.RegularExpressions;
using Nina.Domain.Common;

namespace Nina.Domain.Orders;

/// <summary>
/// Número legible único del pedido (D-07): UUID como PK + correlativo visible.
/// Formato: <c>ORD-AAAA-NNNNNN</c> (ej. <c>ORD-2026-000123</c>).
/// La unicidad se garantiza con índice único en persistencia (UX_orders_order_number, FASE 4).
/// </summary>
public sealed partial class OrderNumber
{
    public string Value { get; }

    private OrderNumber(string value)
    {
        Value = value;
    }

    public static OrderNumber Parse(string value)
    {
        var normalized = Guard.RequiredText(value, "order.number_invalid", "orderNumber")
            .ToUpperInvariant();

        if (!Pattern().IsMatch(normalized))
        {
            throw new DomainValidationException(
                "order.number_invalid",
                $"Número de pedido inválido: '{value}'. Formato esperado ORD-AAAA-NNNNNN.");
        }

        return new OrderNumber(normalized);
    }

    /// <summary>Compone el correlativo a partir del año y la secuencia (la secuencia la aporta la persistencia).</summary>
    public static OrderNumber ForSequence(int year, long sequence)
    {
        if (year is < 1000 or > 9999)
        {
            throw new DomainValidationException(
                "order.number_invalid",
                $"Año inválido para el número de pedido: {year}.");
        }

        if (sequence is < 1 or > 999_999)
        {
            throw new DomainValidationException(
                "order.number_invalid",
                $"Secuencia inválida para el número de pedido: {sequence}.");
        }

        return new OrderNumber(FormattableString.Invariant($"ORD-{year:D4}-{sequence:D6}"));
    }

    [GeneratedRegex(@"^ORD-\d{4}-\d{6}$")]
    private static partial Regex Pattern();

    public override string ToString() => Value;
}
