using Nina.Domain.Common;
using Nina.Domain.Orders;
using Nina.Infrastructure.Persistence.Converters;
using Shouldly;

namespace Nina.InfrastructureTests.Persistence;

public class ConverterTests
{
    [Fact]
    public void MoneyConverter_roundtrips_Money_and_decimal()
    {
        var converter = new MoneyConverter();
        var toProvider = converter.ConvertToProviderExpression.Compile();
        var fromProvider = converter.ConvertFromProviderExpression.Compile();

        toProvider(new Money(123.45m)).ShouldBe(123.45m);
        fromProvider(123.45m).ShouldBe(new Money(123.45m));
    }

    [Fact]
    public void MoneyConverter_rounds_values_through_Money()
    {
        var converter = new MoneyConverter();
        var toProvider = converter.ConvertToProviderExpression.Compile();
        var fromProvider = converter.ConvertFromProviderExpression.Compile();

        fromProvider(10.125m).Amount.ShouldBe(10.13m);
        toProvider(new Money(10.125m)).ShouldBe(10.13m);
    }

    [Fact]
    public void OrderNumberConverter_roundtrips_OrderNumber_and_string()
    {
        var converter = new OrderNumberConverter();
        var toProvider = converter.ConvertToProviderExpression.Compile();
        var fromProvider = converter.ConvertFromProviderExpression.Compile();
        var orderNumber = OrderNumber.Parse("ORD-2026-000123");

        toProvider(orderNumber).ShouldBe("ORD-2026-000123");
        fromProvider("ORD-2026-000123").Value.ShouldBe("ORD-2026-000123");
    }

    [Fact]
    public void OrderNumberConverter_rejects_invalid_provider_values()
    {
        var converter = new OrderNumberConverter();
        var fromProvider = converter.ConvertFromProviderExpression.Compile();

        Should.Throw<DomainValidationException>(() => fromProvider("PEDIDO-2026-000123"));
    }
}
