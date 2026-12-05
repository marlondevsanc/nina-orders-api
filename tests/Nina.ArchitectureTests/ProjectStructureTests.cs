using System.Text.Json;
using System.Xml.Linq;
using Shouldly;

namespace Nina.ArchitectureTests;

public class ProjectStructureTests
{
    private static readonly string RepoRoot = FindRepoRoot();

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Nina.sln")))
        {
            directory = directory.Parent;
        }

        directory.ShouldNotBeNull("no se encontró Nina.sln sobre el directorio de salida de las pruebas");
        return directory!.FullName;
    }

    private static XDocument LoadProject(string relativePath) =>
        XDocument.Load(Path.Combine(RepoRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));

    private static string[] ProjectReferences(string relativePath) =>
        LoadProject(relativePath)
            .Descendants("ProjectReference")
            .Select(element => Path.GetFileNameWithoutExtension(element.Attribute("Include")!.Value))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

    private static string[] PackageReferences(string relativePath) =>
        LoadProject(relativePath)
            .Descendants("PackageReference")
            .Select(element => element.Attribute("Include")!.Value)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

    private static string? TargetFramework(string relativePath) =>
        LoadProject(relativePath).Descendants("TargetFramework").FirstOrDefault()?.Value;

    [Fact]
    public void Domain_has_no_project_nor_package_references()
    {
        ProjectReferences("src/Nina.Domain/Nina.Domain.csproj").ShouldBeEmpty();
        PackageReferences("src/Nina.Domain/Nina.Domain.csproj").ShouldBeEmpty();
    }

    [Fact]
    public void Application_references_only_Domain()
    {
        ProjectReferences("src/Nina.Application/Nina.Application.csproj")
            .ShouldBe(new[] { "Nina.Domain" });
    }

    [Fact]
    public void Infrastructure_references_Application_and_Domain()
    {
        ProjectReferences("src/Nina.Infrastructure/Nina.Infrastructure.csproj")
            .ShouldBe(new[] { "Nina.Application", "Nina.Domain" });
    }

    [Fact]
    public void Api_references_Application_and_Infrastructure_but_not_Domain_directly()
    {
        var references = ProjectReferences("src/Nina.Api/Nina.Api.csproj");
        references.ShouldBe(new[] { "Nina.Application", "Nina.Infrastructure" });
        references.ShouldNotContain("Nina.Domain");
    }

    [Fact]
    public void UnitTests_reference_Domain_and_Application()
    {
        ProjectReferences("tests/Nina.UnitTests/Nina.UnitTests.csproj")
            .ShouldBe(new[] { "Nina.Application", "Nina.Domain" });
    }

    [Fact]
    public void IntegrationTests_reference_Api()
    {
        ProjectReferences("tests/Nina.IntegrationTests/Nina.IntegrationTests.csproj")
            .ShouldBe(new[] { "Nina.Api" });
    }

    [Fact]
    public void ArchitectureTests_do_not_reference_src_projects()
    {
        ProjectReferences("tests/Nina.ArchitectureTests/Nina.ArchitectureTests.csproj")
            .ShouldBeEmpty();
    }

    [Fact]
    public void Every_project_targets_net10_0()
    {
        string[] projects =
        [
            "src/Nina.Domain/Nina.Domain.csproj",
            "src/Nina.Application/Nina.Application.csproj",
            "src/Nina.Infrastructure/Nina.Infrastructure.csproj",
            "src/Nina.Api/Nina.Api.csproj",
            "tests/Nina.UnitTests/Nina.UnitTests.csproj",
            "tests/Nina.IntegrationTests/Nina.IntegrationTests.csproj",
            "tests/Nina.ArchitectureTests/Nina.ArchitectureTests.csproj",
        ];

        foreach (var project in projects)
        {
            TargetFramework(project).ShouldBe("net10.0", $"proyecto {project}");
        }
    }

    [Fact]
    public void Api_packages_are_exactly_openapi_serilog_and_swagger_ui()
    {
        PackageReferences("src/Nina.Api/Nina.Api.csproj")
            .ShouldBe(new[] { "Microsoft.AspNetCore.OpenApi", "Serilog.AspNetCore", "Swashbuckle.AspNetCore.SwaggerUI" });
    }

    [Fact]
    public void Central_package_management_is_enabled_and_D01_mediator_is_pinned()
    {
        var document = XDocument.Load(Path.Combine(RepoRoot, "Directory.Packages.props"));

        document.Descendants("ManagePackageVersionsCentrally").FirstOrDefault()?.Value
            .ShouldBe("true");

        var pinned = document.Descendants("PackageVersion")
            .Select(element => element.Attribute("Include")!.Value)
            .ToHashSet(StringComparer.Ordinal);

        pinned.ShouldContain("Mediator.Abstractions");
        pinned.ShouldContain("Mediator.SourceGenerator");
        pinned.ShouldContain("xunit.v3");
    }

    [Fact]
    public void Global_json_pins_sdk_10_and_mtp_test_runner()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "global.json")));

        document.RootElement.GetProperty("sdk").GetProperty("version").GetString()!
            .ShouldStartWith("10.");
        document.RootElement.GetProperty("test").GetProperty("runner").GetString()
            .ShouldBe("Microsoft.Testing.Platform");
    }
}
