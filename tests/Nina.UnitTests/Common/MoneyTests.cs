using Nina.Domain.Common;
using Shouldly;

namespace Nina.UnitTests.Common;

public class MoneyTests
{
    [Fact]
    public void Constructor_rounds_to_two_decimals_away_from_zero()
    {
        new Money(10.005m).Amount.ShouldBe(10.01m);
        new Money(10.004m).Amount.ShouldBe(10.00m);
        new Money(-2.675m).Amount.ShouldBe(-2.68m);
    }

    [Fact]
    public void Implicit_conversion_from_decimal_applies_rounding()
    {
        Money money = 15.5m;

        money.Amount.ShouldBe(15.50m);
    }

    [Fact]
    public void Addition_and_subtraction_keep_two_decimals()
    {
        (Money.From(10.25m) + Money.From(5.10m)).Amount.ShouldBe(15.35m);
        (Money.From(10m) - Money.From(3.55m)).Amount.ShouldBe(6.45m);
    }

    [Fact]
    public void Comparisons_order_amounts()
    {
        (Money.From(5m) < Money.From(10m)).ShouldBeTrue();
        (Money.From(10m) > Money.From(5m)).ShouldBeTrue();
        (Money.From(5m) <= Money.From(5m)).ShouldBeTrue();
        (Money.From(6m) >= Money.From(5m)).ShouldBeTrue();
    }

    [Fact]
    public void Max_returns_the_greater_amount()
    {
        Money.Max(Money.From(3m), Money.From(7m)).Amount.ShouldBe(7m);
        Money.Max(Money.From(7m), Money.From(3m)).Amount.ShouldBe(7m);
    }

    [Fact]
    public void Zero_and_sign_helpers_report_correctly()
    {
        Money.Zero.IsZero.ShouldBeTrue();
        Money.From(0m).ShouldBe(Money.Zero);
        Money.From(-1.5m).IsNegative.ShouldBeTrue();
        Money.From(1.5m).IsPositive.ShouldBeTrue();
    }

    [Fact]
    public void Equality_is_by_amount_after_rounding()
    {
        Money.From(10m).ShouldBe(Money.From(10.001m));
        Money.From(10m).ShouldNotBe(Money.From(10.01m));
    }

    [Fact]
    public void ToString_shows_two_decimals_invariantly()
    {
        Money.From(15.5m).ToString().ShouldBe("15.50");
        Money.Zero.ToString().ShouldBe("0.00");
    }

    [Fact]
    public void Multiplication_by_quantity_keeps_two_decimals()
    {
        (Money.From(150.25m) * 3).Amount.ShouldBe(450.75m);
        (2 * Money.From(150.25m)).Amount.ShouldBe(300.50m);
    }
}
