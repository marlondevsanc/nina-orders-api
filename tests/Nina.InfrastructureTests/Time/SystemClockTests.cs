using Nina.Application.Common.Abstractions;
using Nina.Infrastructure.Time;
using Shouldly;

namespace Nina.InfrastructureTests.Time;

public class SystemClockTests
{
    [Fact]
    public void UtcNow_returns_current_utc_instant()
    {
        IDateTime clock = new SystemClock();

        var before = DateTimeOffset.UtcNow;
        var value = clock.UtcNow;
        var after = DateTimeOffset.UtcNow;

        value.Offset.ShouldBe(TimeSpan.Zero);
        value.ShouldBeGreaterThanOrEqualTo(before);
        value.ShouldBeLessThanOrEqualTo(after);
    }
}
