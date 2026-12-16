using Microsoft.EntityFrameworkCore;
using Nina.Application.Common.Exceptions;
using Nina.Domain.Clients;
using Nina.Domain.Orders;
using Nina.Domain.Payments;
using Nina.Domain.Products;
using Nina.Domain.Users;

namespace Nina.Infrastructure.Persistence;

public class NinaDbContext : DbContext
{
    public NinaDbContext(DbContextOptions<NinaDbContext> options)
        : base(options)
    {
    }

    public DbSet<Client> Clients => Set<Client>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<OrderLine> OrderLines => Set<OrderLine>();

    public DbSet<OrderStatusHistoryEntry> OrderStatusHistory => Set<OrderStatusHistoryEntry>();

    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<Refund> Refunds => Set<Refund>();

    public DbSet<User> Users => Set<User>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<Domain.Common.Money>()
            .HaveConversion<Converters.MoneyConverter>();
        configurationBuilder.Properties<OrderNumber>()
            .HaveConversion<Converters.OrderNumberConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NinaDbContext).Assembly);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        try
        {
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw TranslateConcurrencyException(exception);
        }
    }

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw TranslateConcurrencyException(exception);
        }
    }

    private static ConcurrencyException TranslateConcurrencyException(DbUpdateConcurrencyException exception) =>
        new(
            "concurrency.conflict",
            "La operación no se pudo completar porque el registro fue modificado por otra operación. " +
            "Recargue los datos e inténtelo de nuevo.",
            exception);
}
