using Nina.Domain.Common;
using Nina.Domain.Orders;
using Shouldly;

namespace Nina.UnitTests.Orders;

public class OrderNumberTests
{
    [Fact]
    public void Parse_accepts_the_correlative_format()
    {
        var number = OrderNumber.Parse("ORD-2026-000123");

        number.Value.ShouldBe("ORD-2026-000123");
        number.ToString().ShouldBe("ORD-2026-000123");
    }

    [Fact]
    public void Parse_normalizes_to_uppercase()
    {
        OrderNumber.Parse("ord-2026-000123").Value.ShouldBe("ORD-2026-000123");
    }

    [Fact]
    public void Parse_with_invalid_format_throws()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            OrderNumber.Parse("PEDIDO-123");
        });

        exception.Code.ShouldBe("order.number_invalid");
    }

    [Fact]
    public void Parse_with_null_throws()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            OrderNumber.Parse(null!);
        });

        exception.Code.ShouldBe("order.number_invalid");
    }

    [Fact]
    public void ForSequence_composes_the_visible_correlative()
    {
        OrderNumber.ForSequence(2026, 123).Value.ShouldBe("ORD-2026-000123");
        OrderNumber.ForSequence(2026, 1).Value.ShouldBe("ORD-2026-000001");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1_000_000)]
    [InlineData(-5)]
    public void ForSequence_with_out_of_range_sequence_throws(long sequence)
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            OrderNumber.ForSequence(2026, sequence);
        });

        exception.Code.ShouldBe("order.number_invalid");
    }

    [Theory]
    [InlineData(999)]
    [InlineData(10_000)]
    public void ForSequence_with_invalid_year_throws(int year)
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            OrderNumber.ForSequence(year, 1);
        });

        exception.Code.ShouldBe("order.number_invalid");
    }
}
