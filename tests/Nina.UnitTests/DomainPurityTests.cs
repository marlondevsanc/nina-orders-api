using System.Reflection;
using Shouldly;

namespace Nina.UnitTests;

public class DomainPurityTests
{
    private static readonly string[] AllowedPrefixes = ["System", "netstandard", "Microsoft.CSharp"];

    [Fact]
    public void Nina_Domain_only_references_the_base_class_library()
    {
        var domainAssembly = Assembly.LoadFrom(
            Path.Combine(AppContext.BaseDirectory, "Nina.Domain.dll"));

        var referenced = domainAssembly.GetReferencedAssemblies()
            .Select(assembly => assembly.Name!)
            .ToArray();

        referenced.ShouldNotBeEmpty(
            "Nina.Domain debe compilar con las referencias implícitas del SDK");

        foreach (var name in referenced)
        {
            AllowedPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal))
                .ShouldBeTrue(
                    $"Nina.Domain no debe referenciar '{name}'; solo se permiten ensamblados de la BCL");
        }
    }

    [Fact]
    public void Nina_Domain_does_not_reference_ef_core_web_or_mediator()
    {
        var domainAssembly = Assembly.LoadFrom(
            Path.Combine(AppContext.BaseDirectory, "Nina.Domain.dll"));

        var referenced = domainAssembly.GetReferencedAssemblies()
            .Select(assembly => assembly.Name!)
            .ToArray();

        referenced.ShouldNotContain(name => name.Contains("EntityFramework", StringComparison.Ordinal));
        referenced.ShouldNotContain(name => name.Contains("Npgsql", StringComparison.Ordinal));
        referenced.ShouldNotContain(name => name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
        referenced.ShouldNotContain(name => name.StartsWith("Mediator", StringComparison.Ordinal));
        referenced.ShouldNotContain(name => name.StartsWith("Serilog", StringComparison.Ordinal));
    }
}
