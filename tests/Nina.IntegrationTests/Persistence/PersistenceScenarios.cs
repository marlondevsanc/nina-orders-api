using Nina.Domain.Clients;
using Nina.Domain.Common;
using Nina.Domain.Orders;
using Nina.Domain.Payments;
using Nina.Domain.Products;
using Nina.Domain.Users;

namespace Nina.IntegrationTests.Persistence;

internal sealed record SeededOrder(
    Guid UserId,
    Guid ClientId,
    Guid ProductId,
    Guid OrderId,
    int OrderRowVersion,
    PaymentStatus OrderPaymentStatus,
    Guid? PaymentId,
    int? PaymentRowVersion);

internal static class PersistenceScenarios
{
    private static int _orderSequence;

    public static async Task<SeededOrder> SeedOrderAsync(
        PostgresTestDatabase database,
        decimal total = 500m,
        decimal? paymentAmount = null)
    {
        var now = DateTimeOffset.UtcNow;
        var user = User.Create("Admin de pruebas", $"admin-{Guid.NewGuid():N}", "hash", UserRole.Admin);
        var client = Client.Create("Cliente de pruebas", $"555-{Guid.NewGuid():N}");
        var product = Product.Create("Producto de pruebas", new Money(total));
        var order = Order.Create(
            OrderNumber.ForSequence(2026, Interlocked.Increment(ref _orderSequence)),
            client,
            "Dirección de pruebas",
            now,
            null,
            user.Id,
            [new OrderLineInput(product, 1)]);

        await using var context = database.CreateContext();
        context.Users.Add(user);
        context.Clients.Add(client);
        context.Products.Add(product);
        context.Orders.Add(order);
        await context.SaveChangesAsync();

        Guid? paymentId = null;
        int? paymentRowVersion = null;

        if (paymentAmount is not null)
        {
            var payment = Payment.Create(
                order.Id,
                new Money(paymentAmount.Value),
                PaymentMethod.Efectivo,
                now,
                null,
                user.Id);

            order.ApplyFinancialUpdate(new Money(paymentAmount.Value), Money.Zero);
            context.Payments.Add(payment);
            await context.SaveChangesAsync();

            paymentId = payment.Id;
            paymentRowVersion = payment.RowVersion;
        }

        return new SeededOrder(
            user.Id,
            client.Id,
            product.Id,
            order.Id,
            order.RowVersion,
            order.PaymentStatus,
            paymentId,
            paymentRowVersion);
    }
}
