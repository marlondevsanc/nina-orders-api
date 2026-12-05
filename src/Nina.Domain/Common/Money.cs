using System.Globalization;

namespace Nina.Domain.Common;

/// <summary>
/// Importe monetario en moneda única NIO (C$), con redondeo a 2 decimales (§5.1, D-05).
/// Sin campo de moneda: la moneda es única por diseño. Nunca se usa float/double.
/// </summary>
public readonly record struct Money
{
    public decimal Amount { get; }

    public Money(decimal amount)
    {
        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
    }

    public static Money Zero => new(0m);

    public static Money From(decimal amount) => new(amount);

    public static implicit operator Money(decimal amount) => new(amount);

    public static Money operator +(Money left, Money right) => new(left.Amount + right.Amount);

    public static Money operator -(Money left, Money right) => new(left.Amount - right.Amount);

    public static Money operator *(Money money, decimal factor) => new(money.Amount * factor);

    public static Money operator *(decimal factor, Money money) => money * factor;

    public static bool operator <(Money left, Money right) => left.Amount < right.Amount;

    public static bool operator >(Money left, Money right) => left.Amount > right.Amount;

    public static bool operator <=(Money left, Money right) => left.Amount <= right.Amount;

    public static bool operator >=(Money left, Money right) => left.Amount >= right.Amount;

    public bool IsNegative => Amount < 0m;

    public bool IsZero => Amount == 0m;

    public bool IsPositive => Amount > 0m;

    public static Money Max(Money left, Money right) =>
        left.Amount >= right.Amount ? left : right;

    public override string ToString() =>
        Amount.ToString("0.00", CultureInfo.InvariantCulture);
}
