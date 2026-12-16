using Microsoft.EntityFrameworkCore;
using Nina.Application.Common.Exceptions;
using Nina.Domain.Common;
using Nina.Domain.Orders;
using Nina.Domain.Payments;
using Nina.Infrastructure.Persistence;
using Shouldly;

namespace Nina.IntegrationTests.Persistence;

public class ConcurrencyPersistenceTests : IAsyncLifetime
{
    private PostgresTestDatabase? _database;

    public async ValueTask InitializeAsync()
    {
        _database = await PostgresTestDatabase.TryCreateAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }

    [Fact]
    public async Task A_order_conflict_rejects_the_stale_update_and_preserves_the_winner()
    {
        var database = RequireDatabase();
        var ct = TestContext.Current.CancellationToken;
        var seed = await PersistenceScenarios.SeedOrderAsync(database);
        var changedAt = DateTimeOffset.UtcNow;

        await using var staleContext = database.CreateContext();
        await using var winnerContext = database.CreateContext();
        var staleOrder = await staleContext.Orders.SingleAsync(order => order.Id == seed.OrderId, ct);
        var winnerOrder = await winnerContext.Orders.SingleAsync(order => order.Id == seed.OrderId, ct);

        staleOrder.RowVersion.ShouldBe(0);
        winnerOrder.RowVersion.ShouldBe(0);

        staleOrder.ChangeStatus(OrderStatus.Confirmado, changedAt, seed.UserId);
        winnerOrder.Cancel(changedAt, seed.UserId, "Cancelación concurrente ganadora");
        staleOrder.RowVersion.ShouldBe(1);
        winnerOrder.RowVersion.ShouldBe(1);

        await winnerContext.SaveChangesAsync(ct);
        var conflict = await Should.ThrowAsync<ConcurrencyException>(
            async () => await staleContext.SaveChangesAsync(ct));

        conflict.Code.ShouldBe("concurrency.conflict");
        conflict.InnerException.ShouldBeOfType<DbUpdateConcurrencyException>();

        await using var verifyContext = database.CreateContext();
        var persisted = await verifyContext.Orders
            .Include(order => order.StatusHistory)
            .SingleAsync(order => order.Id == seed.OrderId, ct);

        persisted.Status.ShouldBe(OrderStatus.Cancelado);
        persisted.RowVersion.ShouldBe(1);
        persisted.StatusHistory.Count.ShouldBe(1);
        persisted.StatusHistory[0].ToStatus.ShouldBe(OrderStatus.Cancelado);
        persisted.StatusHistory[0].Reason.ShouldBe("Cancelación concurrente ganadora");
    }

    [Fact]
    public async Task B_payment_conflict_rejects_the_stale_void_and_preserves_the_winner()
    {
        var database = RequireDatabase();
        var ct = TestContext.Current.CancellationToken;
        var seed = await PersistenceScenarios.SeedOrderAsync(database, paymentAmount: 300m);
        seed.PaymentId.ShouldNotBeNull();
        var voidedAt = DateTimeOffset.UtcNow;

        await using var staleContext = database.CreateContext();
        await using var winnerContext = database.CreateContext();
        var stalePayment = await staleContext.Payments
            .SingleAsync(payment => payment.Id == seed.PaymentId, ct);
        var winnerPayment = await winnerContext.Payments
            .SingleAsync(payment => payment.Id == seed.PaymentId, ct);

        stalePayment.RowVersion.ShouldBe(0);
        winnerPayment.RowVersion.ShouldBe(0);

        stalePayment.Void(voidedAt, seed.UserId, "Anulación perdedora");
        winnerPayment.Void(voidedAt, seed.UserId, "Anulación ganadora");
        stalePayment.RowVersion.ShouldBe(1);
        winnerPayment.RowVersion.ShouldBe(1);

        await winnerContext.SaveChangesAsync(ct);
        var conflict = await Should.ThrowAsync<ConcurrencyException>(
            async () => await staleContext.SaveChangesAsync(ct));

        conflict.Code.ShouldBe("concurrency.conflict");
        conflict.InnerException.ShouldBeOfType<DbUpdateConcurrencyException>();

        await using var verifyContext = database.CreateContext();
        var persisted = await verifyContext.Payments
            .SingleAsync(payment => payment.Id == seed.PaymentId, ct);

        persisted.IsVoided.ShouldBeTrue();
        persisted.VoidReason.ShouldBe("Anulación ganadora");
        persisted.VoidedBy.ShouldBe(seed.UserId);
        persisted.VoidedAt.ShouldNotBeNull();
        persisted.RowVersion.ShouldBe(1);
    }

    [Fact]
    public async Task C_concurrent_refunds_on_the_same_payment_allow_only_one_and_never_over_refund()
    {
        var database = RequireDatabase();
        var ct = TestContext.Current.CancellationToken;
        var seed = await PersistenceScenarios.SeedOrderAsync(database, total: 500m, paymentAmount: 500m);
        seed.PaymentId.ShouldNotBeNull();
        var refundedAt = DateTimeOffset.UtcNow;

        await using var firstContext = database.CreateContext();
        await using var secondContext = database.CreateContext();
        var firstOrder = await firstContext.Orders.SingleAsync(order => order.Id == seed.OrderId, ct);
        var secondOrder = await secondContext.Orders.SingleAsync(order => order.Id == seed.OrderId, ct);
        var firstPayment = await firstContext.Payments.SingleAsync(payment => payment.Id == seed.PaymentId, ct);
        var secondPayment = await secondContext.Payments.SingleAsync(payment => payment.Id == seed.PaymentId, ct);

        firstPayment.RowVersion.ShouldBe(0);
        secondPayment.RowVersion.ShouldBe(0);

        firstPayment.RegisterRefund(new Money(300m), refundedAt, "Devolución concurrente", seed.UserId);
        secondPayment.RegisterRefund(new Money(300m), refundedAt, "Devolución concurrente", seed.UserId);
        firstOrder.ApplyFinancialUpdate(new Money(500m), new Money(300m));
        secondOrder.ApplyFinancialUpdate(new Money(500m), new Money(300m));

        firstPayment.RowVersion.ShouldBe(1);
        secondPayment.RowVersion.ShouldBe(1);

        var results = await RunConcurrentlyAsync(
            () => SaveAttemptAsync(firstContext, ct),
            () => SaveAttemptAsync(secondContext, ct));

        results.Count(result => result == "winner").ShouldBe(1);
        results.Count(result => result == "conflict:concurrency.conflict").ShouldBe(1);

        await using var verifyContext = database.CreateContext();
        var persistedOrder = await verifyContext.Orders.SingleAsync(order => order.Id == seed.OrderId, ct);
        var persistedPayment = await verifyContext.Payments
            .Include(payment => payment.Refunds)
            .SingleAsync(payment => payment.Id == seed.PaymentId, ct);

        persistedOrder.RowVersion.ShouldBe(2);
        persistedOrder.PaymentStatus.ShouldBe(PaymentStatus.Parcial);
        persistedPayment.RowVersion.ShouldBe(1);
        persistedPayment.RefundedTotal.ShouldBe(new Money(300m));
        persistedPayment.Refunds.Count.ShouldBe(1);
        persistedPayment.Refunds.Single().Amount.ShouldBe(new Money(300m));
    }

    [Fact]
    public async Task D_conflict_on_a_joint_financial_update_rolls_back_order_payment_and_refund_as_one_unit()
    {
        var database = RequireDatabase();
        var ct = TestContext.Current.CancellationToken;
        var seed = await PersistenceScenarios.SeedOrderAsync(database, total: 500m, paymentAmount: 500m);
        seed.PaymentId.ShouldNotBeNull();
        var changedAt = DateTimeOffset.UtcNow;

        await using var staleContext = database.CreateContext();
        var staleOrder = await staleContext.Orders.SingleAsync(order => order.Id == seed.OrderId, ct);
        var stalePayment = await staleContext.Payments.SingleAsync(payment => payment.Id == seed.PaymentId, ct);

        staleOrder.RowVersion.ShouldBe(seed.OrderRowVersion);
        staleOrder.PaymentStatus.ShouldBe(seed.OrderPaymentStatus);
        stalePayment.RowVersion.ShouldBe(0);

        await using (var winnerContext = database.CreateContext())
        {
            var winnerPayment = await winnerContext.Payments
                .SingleAsync(payment => payment.Id == seed.PaymentId, ct);
            winnerPayment.Void(changedAt, seed.UserId, "Anulación ganadora");
            await winnerContext.SaveChangesAsync(ct);
        }

        stalePayment.RegisterRefund(new Money(100m), changedAt, "Devolución que debe revertirse", seed.UserId);
        staleOrder.ApplyFinancialUpdate(new Money(500m), new Money(100m));

        var conflict = await Should.ThrowAsync<ConcurrencyException>(
            async () => await staleContext.SaveChangesAsync(ct));
        conflict.Code.ShouldBe("concurrency.conflict");
        conflict.InnerException.ShouldBeOfType<DbUpdateConcurrencyException>();

        await using var verifyContext = database.CreateContext();
        var persistedOrder = await verifyContext.Orders.SingleAsync(order => order.Id == seed.OrderId, ct);
        var persistedPayment = await verifyContext.Payments
            .Include(payment => payment.Refunds)
            .SingleAsync(payment => payment.Id == seed.PaymentId, ct);

        persistedOrder.RowVersion.ShouldBe(seed.OrderRowVersion);
        persistedOrder.PaymentStatus.ShouldBe(seed.OrderPaymentStatus);
        persistedPayment.IsVoided.ShouldBeTrue();
        persistedPayment.VoidReason.ShouldBe("Anulación ganadora");
        persistedPayment.RowVersion.ShouldBe(1);
        persistedPayment.RefundedTotal.ShouldBe(Money.Zero);
        persistedPayment.Refunds.ShouldBeEmpty();
    }

    [Fact]
    public async Task E_every_mutation_increments_row_version_exactly_once_and_unchanged_entities_are_not_updated()
    {
        var database = RequireDatabase();
        var ct = TestContext.Current.CancellationToken;
        var seed = await PersistenceScenarios.SeedOrderAsync(database, total: 500m);
        var now = DateTimeOffset.UtcNow;
        Guid firstPaymentId;
        Guid secondPaymentId;

        await using (var context = database.CreateContext())
        {
            var order = await context.Orders.SingleAsync(entity => entity.Id == seed.OrderId, ct);
            order.ChangeStatus(OrderStatus.Confirmado, now, seed.UserId);
            order.RowVersion.ShouldBe(1);
            await context.SaveChangesAsync(ct);
        }

        await using (var context = database.CreateContext())
        {
            var order = await context.Orders.SingleAsync(entity => entity.Id == seed.OrderId, ct);
            (await context.SaveChangesAsync(ct)).ShouldBe(0);
            order.RowVersion.ShouldBe(1);
        }

        await using (var context = database.CreateContext())
        {
            var order = await context.Orders.SingleAsync(entity => entity.Id == seed.OrderId, ct);
            var payment = Payment.Create(
                order.Id,
                new Money(100m),
                PaymentMethod.Efectivo,
                now,
                null,
                seed.UserId);

            order.PaymentStatus.ShouldBe(PaymentStatus.SinPago);
            order.ApplyFinancialUpdate(new Money(100m), Money.Zero);
            order.PaymentStatus.ShouldBe(PaymentStatus.Parcial);
            order.RowVersion.ShouldBe(2);
            payment.RowVersion.ShouldBe(0);

            context.Payments.Add(payment);
            await context.SaveChangesAsync(ct);
            firstPaymentId = payment.Id;
        }

        await using (var context = database.CreateContext())
        {
            var order = await context.Orders.SingleAsync(entity => entity.Id == seed.OrderId, ct);
            var payment = Payment.Create(
                order.Id,
                new Money(50m),
                PaymentMethod.Tarjeta,
                now,
                null,
                seed.UserId);

            order.PaymentStatus.ShouldBe(PaymentStatus.Parcial);
            order.ApplyFinancialUpdate(new Money(150m), Money.Zero);
            order.PaymentStatus.ShouldBe(PaymentStatus.Parcial);
            order.RowVersion.ShouldBe(3);
            payment.RowVersion.ShouldBe(0);

            context.Payments.Add(payment);
            await context.SaveChangesAsync(ct);
            secondPaymentId = payment.Id;
        }

        await using (var context = database.CreateContext())
        {
            var order = await context.Orders.SingleAsync(entity => entity.Id == seed.OrderId, ct);
            var payment = await context.Payments.SingleAsync(entity => entity.Id == secondPaymentId, ct);

            payment.RegisterRefund(new Money(25m), now, "Devolución parcial", seed.UserId);
            order.ApplyFinancialUpdate(new Money(150m), new Money(25m));
            payment.RowVersion.ShouldBe(1);
            order.RowVersion.ShouldBe(4);

            await context.SaveChangesAsync(ct);
        }

        await using (var context = database.CreateContext())
        {
            var order = await context.Orders.SingleAsync(entity => entity.Id == seed.OrderId, ct);
            var payment = await context.Payments.SingleAsync(entity => entity.Id == firstPaymentId, ct);

            payment.Void(now, seed.UserId, "Anulación de prueba");
            order.ApplyFinancialUpdate(new Money(50m), new Money(25m));
            payment.RowVersion.ShouldBe(1);
            order.RowVersion.ShouldBe(5);

            await context.SaveChangesAsync(ct);
        }

        await using (var verifyContext = database.CreateContext())
        {
            var persistedOrder = await verifyContext.Orders.SingleAsync(order => order.Id == seed.OrderId, ct);
            var firstPayment = await verifyContext.Payments
                .Include(payment => payment.Refunds)
                .SingleAsync(payment => payment.Id == firstPaymentId, ct);
            var secondPayment = await verifyContext.Payments
                .Include(payment => payment.Refunds)
                .SingleAsync(payment => payment.Id == secondPaymentId, ct);

            persistedOrder.RowVersion.ShouldBe(5);
            persistedOrder.PaymentStatus.ShouldBe(PaymentStatus.Parcial);
            firstPayment.RowVersion.ShouldBe(1);
            firstPayment.IsVoided.ShouldBeTrue();
            firstPayment.RefundedTotal.ShouldBe(Money.Zero);
            firstPayment.Refunds.ShouldBeEmpty();
            secondPayment.RowVersion.ShouldBe(1);
            secondPayment.RefundedTotal.ShouldBe(new Money(25m));
            secondPayment.Refunds.Count.ShouldBe(1);
        }

        await using (var noOpContext = database.CreateContext())
        {
            _ = await noOpContext.Orders
                .Include(order => order.Lines)
                .SingleAsync(order => order.Id == seed.OrderId, ct);
            _ = await noOpContext.Payments
                .Include(payment => payment.Refunds)
                .Where(payment => payment.OrderId == seed.OrderId)
                .ToListAsync(ct);

            (await noOpContext.SaveChangesAsync(ct)).ShouldBe(0);
        }
    }

    [Fact]
    public async Task F_concurrent_financial_operations_are_stable_across_repetitions()
    {
        var database = RequireDatabase();
        var ct = TestContext.Current.CancellationToken;

        for (var iteration = 0; iteration < 4; iteration++)
        {
            var seed = await PersistenceScenarios.SeedOrderAsync(database, total: 500m);
            var now = DateTimeOffset.UtcNow;

            await using var firstContext = database.CreateContext();
            await using var secondContext = database.CreateContext();
            var firstOrder = await firstContext.Orders.SingleAsync(order => order.Id == seed.OrderId, ct);
            var secondOrder = await secondContext.Orders.SingleAsync(order => order.Id == seed.OrderId, ct);

            firstOrder.RowVersion.ShouldBe(0);
            secondOrder.RowVersion.ShouldBe(0);

            var firstPayment = Payment.Create(
                firstOrder.Id,
                new Money(100m),
                PaymentMethod.Efectivo,
                now,
                "primer intento",
                seed.UserId);
            var secondPayment = Payment.Create(
                secondOrder.Id,
                new Money(100m),
                PaymentMethod.Tarjeta,
                now,
                "segundo intento",
                seed.UserId);

            firstOrder.ApplyFinancialUpdate(new Money(100m), Money.Zero);
            secondOrder.ApplyFinancialUpdate(new Money(100m), Money.Zero);
            firstContext.Payments.Add(firstPayment);
            secondContext.Payments.Add(secondPayment);

            var results = await RunConcurrentlyAsync(
                () => SaveAttemptAsync(firstContext, ct),
                () => SaveAttemptAsync(secondContext, ct));

            results.Count(result => result == "winner").ShouldBe(1, $"iteración {iteration}");
            results.Count(result => result == "conflict:concurrency.conflict")
                .ShouldBe(1, $"iteración {iteration}");

            await using var verifyContext = database.CreateContext();
            var persistedOrder = await verifyContext.Orders
                .SingleAsync(order => order.Id == seed.OrderId, ct);
            var persistedPayments = await verifyContext.Payments
                .Where(payment => payment.OrderId == seed.OrderId)
                .ToListAsync(ct);

            persistedOrder.RowVersion.ShouldBe(1);
            persistedOrder.PaymentStatus.ShouldBe(PaymentStatus.Parcial);
            persistedPayments.Count.ShouldBe(1);
            persistedPayments[0].Amount.ShouldBe(new Money(100m));
            persistedPayments[0].RowVersion.ShouldBe(0);
        }
    }

    private PostgresTestDatabase RequireDatabase()
    {
        Assert.SkipUnless(
            _database is not null,
            $"Defina {PostgresTestDatabase.ConnectionStringVariable} con una conexión de administración " +
            "a PostgreSQL 16 para ejecutar estas pruebas de integración.");

        return _database!;
    }

    private static async Task<string> SaveAttemptAsync(
        NinaDbContext context,
        CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return "winner";
        }
        catch (ConcurrencyException exception)
        {
            return $"conflict:{exception.Code}";
        }
    }

    private static async Task<string[]> RunConcurrentlyAsync(
        Func<Task<string>> first,
        Func<Task<string>> second)
    {
        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var arrived = 0;

        async Task<string> RunAsync(Func<Task<string>> action)
        {
            if (Interlocked.Increment(ref arrived) == 2)
            {
                barrier.SetResult();
            }

            await barrier.Task;
            return await action();
        }

        return await Task.WhenAll(RunAsync(first), RunAsync(second));
    }
}
