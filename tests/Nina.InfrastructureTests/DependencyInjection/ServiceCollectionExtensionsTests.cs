using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Domain.Clients;
using Nina.Domain.Orders;
using Nina.Domain.Payments;
using Nina.Domain.Products;
using Nina.Domain.Users;
using Nina.Infrastructure;
using Nina.Infrastructure.Auth;
using Nina.Infrastructure.Persistence;
using Nina.Infrastructure.Persistence.Repositories;
using Nina.Infrastructure.Time;
using Shouldly;

namespace Nina.InfrastructureTests.DependencyInjection;

public class ServiceCollectionExtensionsTests
{
    private const string ConnectionString =
        "Host=127.0.0.1;Port=5432;Database=nina_di_tests;Username=nina;Password=nina";

    [Fact]
    public void Add_infrastructure_registers_persistence_repositories_uow_clock_and_anonymous_user()
    {
        var services = new ServiceCollection();
        services.AddInfrastructure(ConnectionString);

        AssertLifetime<NinaDbContext>(services, ServiceLifetime.Scoped);
        AssertLifetime<IClientRepository, ClientRepository>(services, ServiceLifetime.Scoped);
        AssertLifetime<IProductRepository, ProductRepository>(services, ServiceLifetime.Scoped);
        AssertLifetime<IOrderRepository, OrderRepository>(services, ServiceLifetime.Scoped);
        AssertLifetime<IPaymentRepository, PaymentRepository>(services, ServiceLifetime.Scoped);
        AssertLifetime<IUserRepository, UserRepository>(services, ServiceLifetime.Scoped);
        AssertLifetime<IUnitOfWork, UnitOfWork>(services, ServiceLifetime.Scoped);
        AssertLifetime<ICurrentUser, CurrentUser>(services, ServiceLifetime.Scoped);
        AssertLifetime<IDateTime, SystemClock>(services, ServiceLifetime.Singleton);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var currentUser = scope.ServiceProvider.GetRequiredService<ICurrentUser>();

        currentUser.ShouldBeSameAs(scope.ServiceProvider.GetRequiredService<CurrentUser>());
        currentUser.IsAuthenticated.ShouldBeFalse();
        currentUser.UserId.ShouldBe(Guid.Empty);
        currentUser.Role.ShouldBeNull();
        scope.ServiceProvider.GetRequiredService<IDateTime>().ShouldBeOfType<SystemClock>();
        scope.ServiceProvider.GetRequiredService<NinaDbContext>().ShouldNotBeNull();
    }

    [Fact]
    public void Add_infrastructure_rejects_blank_connection_string()
    {
        var services = new ServiceCollection();

        Should.Throw<ArgumentException>(() => services.AddInfrastructure(" "));
    }

    private static void AssertLifetime<TService, TImplementation>(
        IServiceCollection services,
        ServiceLifetime lifetime)
    {
        var descriptor = services.Single(service => service.ServiceType == typeof(TService));
        descriptor.Lifetime.ShouldBe(lifetime);

        if (descriptor.ImplementationType is not null)
        {
            descriptor.ImplementationType.ShouldBe(typeof(TImplementation));
        }
        else
        {
            descriptor.ImplementationFactory.ShouldNotBeNull();
        }

        typeof(TService).IsAssignableFrom(typeof(TImplementation)).ShouldBeTrue();
    }

    private static void AssertLifetime<TService>(IServiceCollection services, ServiceLifetime lifetime)
    {
        var descriptor = services.Single(service => service.ServiceType == typeof(TService));
        descriptor.Lifetime.ShouldBe(lifetime);
    }
}
