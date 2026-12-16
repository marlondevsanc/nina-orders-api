using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Nina.Domain.Common;

namespace Nina.Infrastructure.Persistence.Converters;

public sealed class MoneyConverter : ValueConverter<Money, decimal>
{
    public MoneyConverter()
        : base(
            money => money.Amount,
            amount => new Money(amount))
    {
    }
}
