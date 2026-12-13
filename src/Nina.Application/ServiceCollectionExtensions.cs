using Microsoft.Extensions.DependencyInjection;
using Mediator;

namespace Nina.Application;

/// <summary>
/// Punto de composición de la capa Application. FASE 5 (API) lo invoca desde su
/// arranque; en FASE 4 solo se define y se verifica por generación de código/pruebas.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registra los handlers de Application con Mediator (martinothamar). Lifetime
    /// <c>Scoped</c>: los handlers reciben repositorios con alcance por solicitud;
    /// el lifetime por defecto de Mediator (Singleton) crearía dependencias cautivas.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediator(options => options.ServiceLifetime = ServiceLifetime.Scoped);
        return services;
    }
}
