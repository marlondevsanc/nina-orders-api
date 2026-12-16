using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Infrastructure.Auth;
using Nina.Infrastructure.Persistence;
using Nina.Infrastructure.Persistence.Repositories;
using Nina.Infrastructure.Time;

namespace Nina.Infrastructure;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registra persistencia EF Core sobre PostgreSQL, repositorios concretos,
    /// UnitOfWork, reloj UTC y usuario anónimo por defecto. El seed de Admin
    /// se difiere a FASE 6 junto con IPasswordHasher (sin método de hash).
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<NinaDbContext>(options => options.UseNpgsql(connectionString));

        services.AddScoped<IClientRepository, ClientRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddSingleton<IDateTime, SystemClock>();
        services.AddScoped<CurrentUser>();
        services.AddScoped<ICurrentUser>(provider => provider.GetRequiredService<CurrentUser>());

        return services;
    }
}
