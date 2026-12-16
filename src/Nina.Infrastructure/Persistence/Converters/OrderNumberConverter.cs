using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Nina.Domain.Orders;

namespace Nina.Infrastructure.Persistence.Converters;

public sealed class OrderNumberConverter : ValueConverter<OrderNumber, string>
{
    public OrderNumberConverter()
        : base(
            orderNumber => orderNumber.Value,
            value => OrderNumber.Parse(value))
    {
    }
}
