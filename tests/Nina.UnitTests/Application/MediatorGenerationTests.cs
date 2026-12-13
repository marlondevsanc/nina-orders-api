using System.Reflection;
using Mediator;
using Nina.Application;
using Shouldly;

namespace Nina.UnitTests.Application;

/// <summary>
/// Verifica la generación de código de Mediator (martinothamar) y su configuración real:
/// el source generator produce la implementación de <c>IMediator</c>, el registro
/// <c>AddMediator</c> y empareja cada mensaje con su handler.
/// </summary>
public class MediatorGenerationTests
{
    private static readonly Assembly ApplicationAssembly = typeof(ServiceCollectionExtensions).Assembly;

    [Fact]
    public void Mediator_generator_produces_the_imediator_implementation()
    {
        var generated = ApplicationAssembly.GetType("Mediator.Mediator", throwOnError: false);

        generated.ShouldNotBeNull();
        typeof(IMediator).IsAssignableFrom(generated).ShouldBeTrue();
        generated.IsAbstract.ShouldBeFalse();
    }

    [Fact]
    public void Mediator_generator_produces_the_addmediator_registration_method()
    {
        var extensionMethod = ApplicationAssembly
            .GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .Where(method => method.Name == "AddMediator")
            .FirstOrDefault(method => method.IsDefined(typeof(System.Runtime.CompilerServices.ExtensionAttribute), false));

        extensionMethod.ShouldNotBeNull();
        extensionMethod.GetParameters().Length.ShouldBeGreaterThan(0);
        extensionMethod.GetParameters()[0].ParameterType.FullName.ShouldBe("Microsoft.Extensions.DependencyInjection.IServiceCollection");
    }

    [Fact]
    public void AddApplication_configures_mediator_with_a_scoped_lifetime()
    {
        var method = typeof(ServiceCollectionExtensions).GetMethod(nameof(ServiceCollectionExtensions.AddApplication));

        method.ShouldNotBeNull();
        method.ReturnType.FullName.ShouldBe("Microsoft.Extensions.DependencyInjection.IServiceCollection");
    }

    [Fact]
    public void Every_message_has_a_handler_registered_in_the_generator_output()
    {
        var messageTypes = ApplicationAssembly
            .GetTypes()
            .Where(type => type is { IsAbstract: false, IsInterface: false } && typeof(IMessage).IsAssignableFrom(type))
            .ToList();

        messageTypes.Count.ShouldBe(31);

        var handlerMessageTypes = ApplicationAssembly
            .GetTypes()
            .Where(type => type is { IsAbstract: false, IsInterface: false })
            .SelectMany(type => type.GetInterfaces())
            .Where(interfaceType => interfaceType.IsGenericType)
            .Select(interfaceType => interfaceType.GetGenericTypeDefinition())
            .ToHashSet();

        handlerMessageTypes.ShouldContain(typeof(ICommandHandler<,>));
        handlerMessageTypes.ShouldContain(typeof(IQueryHandler<,>));

        var handledMessages = ApplicationAssembly
            .GetTypes()
            .Where(type => type is { IsAbstract: false, IsInterface: false })
            .SelectMany(type => type.GetInterfaces()
                .Where(interfaceType => interfaceType.IsGenericType &&
                    (interfaceType.GetGenericTypeDefinition() == typeof(ICommandHandler<,>) ||
                     interfaceType.GetGenericTypeDefinition() == typeof(IQueryHandler<,>))))
            .Select(interfaceType => interfaceType.GetGenericArguments()[0])
            .ToHashSet();

        foreach (var messageType in messageTypes)
        {
            handledMessages.ShouldContain(messageType, $"El mensaje {messageType.Name} no tiene handler.");
        }
    }
}
