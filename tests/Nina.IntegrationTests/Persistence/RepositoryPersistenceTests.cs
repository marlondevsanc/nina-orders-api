using Microsoft.EntityFrameworkCore;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Application.Orders.Commands;
using Nina.Application.Orders.Handlers;
using Nina.Domain.Clients;
using Nina.Domain.Common;
using Nina.Domain.Orders;
using Nina.Domain.Payments;
using Nina.Domain.Products;
using Nina.Domain.Users;
using Nina.Infrastructure.Auth;
using Nina.Infrastructure.Persistence;
using Nina.Infrastructure.Persistence.Repositories;
using Shouldly;

namespace Nina.IntegrationTests.Persistence;

internal sealed class FixedClock(DateTimeOffset now) : IDateTime
{
    public DateTimeOffset UtcNow { get; set; } = now;
}

public class RepositoryPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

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
    public async Task AddAsync_does_not_save_until_unit_of_work_commits_all_changes()
    {
        var database = RequireDatabase();
        var ct = TestContext.Current.CancellationToken;
        var user = User.Create("Admin", UniqueUsername(), "hash", UserRole.Admin);
        var client = Client.Create("Ana", "8888-0001");
        var product = Product.Create("Pollo", new Money(150m));
        var order = NewOrder(user, client, product, 1);

        await using var context = database.CreateContext();
        var clients = new ClientRepository(context);
        var products = new ProductRepository(context);
        var orders = new OrderRepository(context, new FixedClock(Now));
        var unitOfWork = new UnitOfWork(context);

        context.Users.Add(user);
        await clients.AddAsync(client, ct);
        await products.AddAsync(product, ct);
        await orders.AddAsync(order, ct);

        await using (var beforeCommit = database.CreateContext())
        {
            (await beforeCommit.Users.CountAsync(ct)).ShouldBe(0);
            (await beforeCommit.Clients.CountAsync(ct)).ShouldBe(0);
            (await beforeCommit.Products.CountAsync(ct)).ShouldBe(0);
            (await beforeCommit.Orders.CountAsync(ct)).ShouldBe(0);
        }

        await unitOfWork.SaveChangesAsync(ct);

        await using var verify = database.CreateContext();
        (await verify.Users.CountAsync(ct)).ShouldBe(1);
        (await verify.Clients.CountAsync(ct)).ShouldBe(1);
        (await verify.Products.CountAsync(ct)).ShouldBe(1);
        var persisted = await verify.Orders.Include(entity => entity.Lines).SingleAsync(ct);
        persisted.Lines.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Order_repository_loads_detail_tracking_and_list_without_tracking_or_history()
    {
        var database = RequireDatabase();
        var ct = TestContext.Current.CancellationToken;
        var user = User.Create("Admin", UniqueUsername(), "hash", UserRole.Admin);
        var client = Client.Create("Ana", "8888-0001");
        var product = Product.Create("Pollo", new Money(150m));
        var order = NewOrder(user, client, product, 1);
        order.ChangeStatus(OrderStatus.Confirmado, Now, user.Id);
        order.ChangeStatus(OrderStatus.EnPreparacion, Now.AddMinutes(1), user.Id);

        await using (var seed = database.CreateContext())
        {
            seed.Users.Add(user);
            seed.Clients.Add(client);
            seed.Products.Add(product);
            seed.Orders.Add(order);
            await seed.SaveChangesAsync(ct);
        }

        await using (var detailContext = database.CreateContext())
        {
            var repository = new OrderRepository(detailContext, new FixedClock(Now));
            var loaded = await repository.GetByIdAsync(order.Id, ct);
            loaded.ShouldNotBeNull();
            loaded!.Lines.Count.ShouldBe(1);
            loaded.StatusHistory.Count.ShouldBe(2);
            detailContext.Entry(loaded).State.ShouldBe(EntityState.Unchanged);

            var byNumber = await repository.GetByNumberAsync(order.OrderNumber.Value, ct);
            byNumber.ShouldNotBeNull();
            byNumber!.Id.ShouldBe(order.Id);
            byNumber.Lines.Count.ShouldBe(1);
            byNumber.StatusHistory.Count.ShouldBe(2);

            (await repository.GetByNumberAsync("ORD-2026-999999", ct)).ShouldBeNull();
            (await repository.GetByNumberAsync("invalido", ct)).ShouldBeNull();

            loaded.ChangeStatus(OrderStatus.EnReparto, Now.AddMinutes(2), user.Id);
            await new UnitOfWork(detailContext).SaveChangesAsync(ct);
        }

        await using (var verify = database.CreateContext())
        {
            var persisted = await verify.Orders
                .Include(entity => entity.StatusHistory)
                .SingleAsync(entity => entity.Id == order.Id, ct);
            persisted.Status.ShouldBe(OrderStatus.EnReparto);
            persisted.StatusHistory.Count.ShouldBe(3);
            persisted.RowVersion.ShouldBe(3);
        }

        await using (var listContext = database.CreateContext())
        {
            var repository = new OrderRepository(listContext, new FixedClock(Now));
            var page = await repository.ListAsync(new OrderListFilter(
                null, null, null, null, null, null, null, false, 1, 20), ct);

            page.TotalCount.ShouldBe(1);
            var item = page.Items.Single();
            item.Id.ShouldBe(order.Id);
            item.Lines.Count.ShouldBe(1);
            item.StatusHistory.ShouldBeEmpty();
            listContext.Entry(item).State.ShouldBe(EntityState.Detached);
            listContext.ChangeTracker.Entries<Order>().ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task Order_list_filters_sorts_searches_safely_and_paginates()
    {
        var database = RequireDatabase();
        var ct = TestContext.Current.CancellationToken;
        var user = User.Create("Admin", UniqueUsername(), "hash", UserRole.Admin);
        var ana = Client.Create("Ana Pollo", "8888-0001");
        var beto = Client.Create("Beto 100% Carne", "7777-0002");
        var carla = Client.Create("Carla Pescado", "5555-0003");
        var product = Product.Create("Producto", new Money(100m));

        var order1 = NewOrder(user, ana, product, 1, new DateTimeOffset(2026, 1, 10, 12, 0, 0, TimeSpan.Zero), 1);
        var order2 = NewOrder(user, beto, product, 2, new DateTimeOffset(2026, 2, 10, 12, 0, 0, TimeSpan.Zero), 2);
        var order3 = NewOrder(user, ana, product, 3, new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero), 3);
        var order4 = NewOrder(user, carla, product, 4, new DateTimeOffset(2026, 4, 10, 12, 0, 0, TimeSpan.Zero), 4);

        order2.ChangeStatus(OrderStatus.Confirmado, Now, user.Id);
        order2.ApplyFinancialUpdate(new Money(100m), Money.Zero);
        order3.ChangeStatus(OrderStatus.Confirmado, Now, user.Id);
        order3.ApplyFinancialUpdate(new Money(300m), Money.Zero);
        order4.Cancel(Now, user.Id, "Cancelado para prueba");

        await using (var seed = database.CreateContext())
        {
            seed.Users.Add(user);
            seed.Clients.AddRange(ana, beto, carla);
            seed.Products.Add(product);
            seed.Orders.AddRange(order1, order2, order3, order4);
            await seed.SaveChangesAsync(ct);
        }

        await using var context = database.CreateContext();
        var repository = new OrderRepository(context, new FixedClock(Now));

        var confirmed = await repository.ListAsync(new OrderListFilter(
            OrderStatus.Confirmado, null, null, null, null, null, null, false, 1, 20), ct);
        confirmed.Items.Select(order => order.Id).ShouldBe([order2.Id, order3.Id]);

        var paid = await repository.ListAsync(new OrderListFilter(
            null, PaymentStatus.Pagado, null, null, null, null, null, false, 1, 20), ct);
        paid.Items.Single().Id.ShouldBe(order3.Id);

        var anaOrders = await repository.ListAsync(new OrderListFilter(
            null, null, ana.Id, null, null, null, null, false, 1, 20), ct);
        anaOrders.TotalCount.ShouldBe(2);

        var range = await repository.ListAsync(new OrderListFilter(
            null,
            null,
            null,
            new DateTimeOffset(2026, 2, 10, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 4, 10, 0, 0, 0, TimeSpan.Zero),
            null,
            null,
            false,
            1,
            20), ct);
        range.Items.Select(order => order.Id).ShouldBe([order2.Id, order3.Id]);

        var wildcard = await repository.ListAsync(new OrderListFilter(
            null, null, null, null, null, "%", null, false, 1, 20), ct);
        wildcard.Items.Single().Id.ShouldBe(order2.Id);

        var byNumber = await repository.ListAsync(new OrderListFilter(
            null, null, null, null, null, "ord-2026-000003", null, false, 1, 20), ct);
        byNumber.Items.Single().Id.ShouldBe(order3.Id);

        var byTotalDesc = await repository.ListAsync(new OrderListFilter(
            null, null, null, null, null, null, "total", true, 1, 2), ct);
        byTotalDesc.TotalCount.ShouldBe(4);
        byTotalDesc.Items.Select(order => order.Total.Amount).ShouldBe([400m, 300m]);

        var secondPage = await repository.ListAsync(new OrderListFilter(
            null, null, null, null, null, null, "total", true, 2, 2), ct);
        secondPage.Items.Select(order => order.Total.Amount).ShouldBe([200m, 100m]);

        var byNumberAsc = await repository.ListAsync(new OrderListFilter(
            null, null, null, null, null, null, "orderNumber", false, 1, 2), ct);
        byNumberAsc.Items.Select(order => order.OrderNumber.Value)
            .ShouldBe(["ORD-2026-000001", "ORD-2026-000002"]);

        var latest = await repository.ListAsync(new OrderListFilter(
            null, null, null, null, null, null, "registeredAt", true, 1, 1), ct);
        latest.Items.Single().Id.ShouldBe(order4.Id);
    }

    [Fact]
    public async Task Client_and_product_repositories_filter_search_sort_page_and_return_tracked_reads()
    {
        var database = RequireDatabase();
        var ct = TestContext.Current.CancellationToken;
        var ana = Client.Create("Ana", "8888-0001");
        var beto = Client.Create("Beto 100%", "7777-0002");
        beto.Deactivate();
        var carla = Client.Create("Carla", "5555-0003");

        var pollo = Product.Create("Pollo", new Money(150m));
        var arroz = Product.Create("Arroz 100%", new Money(50m));
        var viejo = Product.Create("Viejo", new Money(300m));
        viejo.Deactivate();

        await using (var seed = database.CreateContext())
        {
            seed.Clients.AddRange(ana, beto, carla);
            seed.Products.AddRange(pollo, arroz, viejo);
            await seed.SaveChangesAsync(ct);
        }

        await using (var context = database.CreateContext())
        {
            var clients = new ClientRepository(context);
            var active = await clients.ListAsync(new ClientListFilter(
                null, true, "name", false, 1, 20), ct);
            active.TotalCount.ShouldBe(2);
            active.Items.Select(client => client.Name).ShouldBe(["Ana", "Carla"]);

            var wildcard = await clients.ListAsync(new ClientListFilter(
                "%", null, null, false, 1, 20), ct);
            wildcard.Items.Single().Name.ShouldBe("Beto 100%");

            var byPhoneDesc = await clients.ListAsync(new ClientListFilter(
                null, null, "phone", true, 1, 1), ct);
            byPhoneDesc.TotalCount.ShouldBe(3);
            byPhoneDesc.Items.Single().Name.ShouldBe("Ana");

            context.ChangeTracker.Entries<Client>().ShouldBeEmpty();
            var trackedClient = await clients.GetByIdAsync(ana.Id, ct);
            trackedClient.ShouldNotBeNull();
            context.Entry(trackedClient!).State.ShouldBe(EntityState.Unchanged);
        }

        await using (var context = database.CreateContext())
        {
            var products = new ProductRepository(context);
            var active = await products.ListAsync(new ProductListFilter(
                null, true, "name", false, 1, 20), ct);
            active.TotalCount.ShouldBe(2);
            active.Items.Select(product => product.Name).ShouldBe(["Arroz 100%", "Pollo"]);

            var wildcard = await products.ListAsync(new ProductListFilter(
                "%", null, null, false, 1, 20), ct);
            wildcard.Items.Single().Name.ShouldBe("Arroz 100%");

            var byPriceDesc = await products.ListAsync(new ProductListFilter(
                null, null, "unitPrice", true, 1, 1), ct);
            byPriceDesc.TotalCount.ShouldBe(3);
            byPriceDesc.Items.Single().Name.ShouldBe("Viejo");

            context.ChangeTracker.Entries<Product>().ShouldBeEmpty();
            var loaded = await products.GetByIdsAsync([pollo.Id, viejo.Id, Guid.NewGuid()], ct);
            loaded.Count.ShouldBe(2);
            loaded.ContainsKey(pollo.Id).ShouldBeTrue();
            (await products.GetByIdsAsync([], ct)).ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task Payment_repository_loads_refunds_tracked_and_lists_payments_by_order()
    {
        var database = RequireDatabase();
        var ct = TestContext.Current.CancellationToken;
        var user = User.Create("Admin", UniqueUsername(), "hash", UserRole.Admin);
        var client = Client.Create("Ana", "8888-0001");
        var product = Product.Create("Pollo", new Money(100m));
        var order = NewOrder(user, client, product, 1, Now, 2);
        var firstPayment = Payment.Create(
            order.Id, new Money(100m), PaymentMethod.Efectivo, Now, "caja-1", user.Id);
        var secondPayment = Payment.Create(
            order.Id, new Money(50m), PaymentMethod.Tarjeta, Now.AddMinutes(1), null, user.Id);
        firstPayment.RegisterRefund(new Money(20m), Now.AddMinutes(2), "Producto dañado", user.Id);
        order.ApplyFinancialUpdate(new Money(150m), new Money(20m));

        await using (var seed = database.CreateContext())
        {
            seed.Users.Add(user);
            seed.Clients.Add(client);
            seed.Products.Add(product);
            seed.Orders.Add(order);
            seed.Payments.AddRange(firstPayment, secondPayment);
            await seed.SaveChangesAsync(ct);
        }

        await using (var context = database.CreateContext())
        {
            var repository = new PaymentRepository(context);
            var payments = await repository.ListByOrderIdAsync(order.Id, ct);
            payments.Count.ShouldBe(2);
            payments[0].Id.ShouldBe(firstPayment.Id);
            payments[0].Refunds.Count.ShouldBe(1);
            payments[0].Refunds.Single().Amount.ShouldBe(new Money(20m));
            payments[1].Id.ShouldBe(secondPayment.Id);
            payments[1].Refunds.ShouldBeEmpty();

            context.Entry(payments[0]).State.ShouldBe(EntityState.Unchanged);
            context.Entry(payments[0].Refunds[0]).State.ShouldBe(EntityState.Unchanged);

            var byId = await repository.GetByIdAsync(firstPayment.Id, ct);
            byId.ShouldNotBeNull();
            byId!.Refunds.Count.ShouldBe(1);
            (await repository.GetByIdAsync(Guid.NewGuid(), ct)).ShouldBeNull();
        }
    }

    [Fact]
    public async Task User_repository_finds_users_by_username_and_id()
    {
        var database = RequireDatabase();
        var ct = TestContext.Current.CancellationToken;
        var user = User.Create("Admin", UniqueUsername(), "hash", UserRole.Admin);

        await using (var seed = database.CreateContext())
        {
            seed.Users.Add(user);
            await seed.SaveChangesAsync(ct);
        }

        await using var context = database.CreateContext();
        var repository = new UserRepository(context);

        var byUsername = await repository.GetByUsernameAsync(user.Username, ct);
        byUsername.ShouldNotBeNull();
        byUsername!.Id.ShouldBe(user.Id);
        var byId = await repository.GetByIdAsync(user.Id, ct);
        byId.ShouldNotBeNull();
        byId!.Username.ShouldBe(user.Username);
        (await repository.GetByUsernameAsync("no-existe", ct)).ShouldBeNull();
        (await repository.GetByIdAsync(Guid.NewGuid(), ct)).ShouldBeNull();
    }

    [Fact]
    public async Task Order_sequence_is_unique_across_concurrent_connections_and_resets_by_Managua_year()
    {
        var database = RequireDatabase();
        var ct = TestContext.Current.CancellationToken;
        var clock = new FixedClock(new DateTimeOffset(2026, 1, 1, 3, 0, 0, TimeSpan.Zero));
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var tasks = Enumerable.Range(0, 8)
            .Select(async _ =>
            {
                await using var context = database.CreateContext();
                var repository = new OrderRepository(context, clock);
                await gate.Task;
                return await repository.GetNextOrderNumberSequenceAsync(ct);
            })
            .ToList();

        gate.SetResult();
        var sequences = await Task.WhenAll(tasks);

        sequences.OrderBy(value => value).ShouldBe([1L, 2L, 3L, 4L, 5L, 6L, 7L, 8L]);

        await using (var context = database.CreateContext())
        {
            var repository = new OrderRepository(context, clock);
            (await repository.GetNextOrderNumberSequenceAsync(ct)).ShouldBe(9L);
        }

        clock.UtcNow = new DateTimeOffset(2026, 1, 1, 6, 0, 0, TimeSpan.Zero);
        await using (var context = database.CreateContext())
        {
            var repository = new OrderRepository(context, clock);
            (await repository.GetNextOrderNumberSequenceAsync(ct)).ShouldBe(1L);
            (await repository.GetNextOrderNumberSequenceAsync(ct)).ShouldBe(2L);
        }
    }

    [Fact]
    public async Task Create_order_handler_end_to_end_uses_Managua_year_and_never_reuses_a_sequence()
    {
        var database = RequireDatabase();
        var ct = TestContext.Current.CancellationToken;
        var user = User.Create("Operador", UniqueUsername(), "hash", UserRole.Operator);
        var client = Client.Create("Ana", "8888-0001");
        var product = Product.Create("Pollo", new Money(150m));

        await using (var seed = database.CreateContext())
        {
            seed.Users.Add(user);
            seed.Clients.Add(client);
            seed.Products.Add(product);
            await seed.SaveChangesAsync(ct);
        }

        var clock = new FixedClock(new DateTimeOffset(2026, 1, 1, 3, 0, 0, TimeSpan.Zero));
        var currentUser = new CurrentUser();
        currentUser.SignIn(user.Id, UserRole.Operator);

        await using var context = database.CreateContext();
        var handler = new CreateOrderHandler(
            new OrderRepository(context, clock),
            new ClientRepository(context),
            new ProductRepository(context),
            clock,
            currentUser,
            new UnitOfWork(context));

        var command = new CreateOrderCommand(
            client.Id,
            "Casa #1",
            null,
            [new CreateOrderLineInput(product.Id, 2)]);

        var first = await handler.Handle(command, ct);
        first.OrderNumber.ShouldBe("ORD-2025-000001");
        first.RegisteredAt.ShouldBe(clock.UtcNow);

        clock.UtcNow = new DateTimeOffset(2026, 1, 1, 6, 0, 0, TimeSpan.Zero);
        var second = await handler.Handle(command, ct);
        second.OrderNumber.ShouldBe("ORD-2026-000001");

        await using var verify = database.CreateContext();
        var persisted = await verify.Orders
            .Include(order => order.Lines)
            .OrderBy(order => order.RegisteredAt)
            .ToListAsync(ct);
        persisted.Count.ShouldBe(2);
        persisted[0].OrderNumber.Value.ShouldBe("ORD-2025-000001");
        persisted[1].OrderNumber.Value.ShouldBe("ORD-2026-000001");
        persisted.ShouldAllBe(order => order.Lines.Count == 1);
    }

    private PostgresTestDatabase RequireDatabase()
    {
        Assert.SkipUnless(
            _database is not null,
            $"Defina {PostgresTestDatabase.ConnectionStringVariable} con una conexión de administración " +
            "a PostgreSQL 16 para ejecutar estas pruebas de integración.");

        return _database!;
    }

    private static string UniqueUsername() => $"user-{Guid.NewGuid():N}";

    private static Order NewOrder(
        User user,
        Client client,
        Product product,
        int sequence,
        DateTimeOffset? registeredAt = null,
        int quantity = 1) =>
        Order.Create(
            OrderNumber.ForSequence(2026, sequence),
            client,
            "Dirección de prueba",
            registeredAt ?? Now,
            null,
            user.Id,
            [new OrderLineInput(product, quantity)]);
}
