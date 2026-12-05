using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace Nina.IntegrationTests;

public class ApiSmokeTests
{
    private static WebApplicationFactory<Program> CreateFactory(string environment) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseEnvironment(environment));

    [Fact]
    public async Task Health_endpoint_returns_healthy_in_development()
    {
        using var factory = CreateFactory("Development");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldContain("Healthy");
    }

    [Fact]
    public async Task Openapi_document_is_served_in_development()
    {
        using var factory = CreateFactory("Development");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/json");

        var json = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(json);
        document.RootElement.TryGetProperty("openapi", out var openapiVersion).ShouldBeTrue();
        openapiVersion.GetString()!.ShouldStartWith("3.");
        document.RootElement.TryGetProperty("info", out _).ShouldBeTrue();
        document.RootElement.TryGetProperty("paths", out var paths).ShouldBeTrue();
        paths.ValueKind.ShouldBe(JsonValueKind.Object);
    }

    [Fact]
    public async Task Swagger_ui_is_available_in_development()
    {
        using var factory = CreateFactory("Development");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/swagger/index.html", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        html.ShouldContain("swagger-ui");
    }

    [Fact]
    public async Task Swagger_ui_is_not_available_in_production()
    {
        using var factory = CreateFactory("Production");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/swagger/index.html", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Production_allows_health_but_hides_openapi_document()
    {
        using var factory = CreateFactory("Production");
        using var client = factory.CreateClient();

        var health = await client.GetAsync("/health", TestContext.Current.CancellationToken);
        health.StatusCode.ShouldBe(HttpStatusCode.OK);

        var openapi = await client.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        openapi.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Unknown_path_returns_404()
    {
        using var factory = CreateFactory("Development");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/this-route-does-not-exist", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
