using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Time;
using Nina.Application.Orders.Commands;
using Nina.Application.Orders.Handlers;
using Nina.Domain.Clients;
using Nina.Domain.Common;
using Nina.Domain.Orders;
using Nina.Domain.Products;
using Nina.UnitTests.Application.Fakes;
using Shouldly;

namespace Nina.UnitTests.Application;

public class BusinessTimeZoneTests
{
    [Fact]
    public void Managua_calendar_year_changes_at_06_utc_and_keeps_utc_minus_six()
    {
        var beforeManaguaNewYear = new DateTimeOffset(2026, 1, 1, 5, 59, 59, TimeSpan.Zero);
        var atManaguaNewYear = new DateTimeOffset(2026, 1, 1, 6, 0, 0, TimeSpan.Zero);

        BusinessTimeZone.GetYear(beforeManaguaNewYear).ShouldBe(2025);
        BusinessTimeZone.GetDate(beforeManaguaNewYear).ShouldBe(new DateOnly(2025, 12, 31));
        BusinessTimeZone.ToLocal(beforeManaguaNewYear).Offset.ShouldBe(TimeSpan.FromHours(-6));

        BusinessTimeZone.GetYear(atManaguaNewYear).ShouldBe(2026);
        BusinessTimeZone.GetDate(atManaguaNewYear).ShouldBe(new DateOnly(2026, 1, 1));
        BusinessTimeZone.ToLocal(atManaguaNewYear).Offset.ShouldBe(TimeSpan.FromHours(-6));
    }

    [Fact]
    public void Managua_has_no_daylight_saving_time_in_summer()
    {
        var instant = new DateTimeOffset(2026, 7, 1, 12, 0, 0, TimeSpan.Zero);

        BusinessTimeZone.ToLocal(instant).Offset.ShouldBe(TimeSpan.FromHours(-6));
        BusinessTimeZone.GetYear(instant).ShouldBe(2026);
    }

    [Fact]
    public async Task Create_order_uses_the_Managua_year_for_the_visible_number_and_captures_one_clock_instant()
    {
        var utcNow = new DateTimeOffset(2026, 1, 1, 3, 0, 0, TimeSpan.Zero);
        var clients = new InMemoryClientRepository();
        var products = new InMemoryProductRepository();
        var orders = new InMemoryOrderRepository();
        var clock = new FakeClock(utcNow);
        var currentUser = new FakeCurrentUser(Guid.NewGuid());
        var unitOfWork = new FakeUnitOfWork();

        var client = Client.Create("Ana", "8888-0001");
        var product = Product.Create("Pollo", new Money(150m));
        var token = TestContext.Current.CancellationToken;
        await clients.AddAsync(client, token);
        await products.AddAsync(product, token);

        var handler = new CreateOrderHandler(orders, clients, products, clock, currentUser, unitOfWork);
        var result = await handler.Handle(
            new CreateOrderCommand(
                client.Id,
                "Casa #1",
                null,
                [new CreateOrderLineInput(product.Id, 2)]),
            token);

        result.OrderNumber.ShouldBe("ORD-2025-000001");
        result.RegisteredAt.ShouldBe(utcNow);
        orders.Items.Single().OrderNumber.Value.ShouldBe("ORD-2025-000001");
        unitOfWork.SaveCount.ShouldBe(1);
    }
}
