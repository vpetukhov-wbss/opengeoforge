using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using OpenGeoForge.Contracts.Health;
using Xunit;

namespace GeoGateway.Api.Tests.Health;

public sealed class HealthEndpointTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(64)]
    public async Task Valid_configured_service_name_boundaries_allow_startup(int length)
    {
        var serviceName = new string('a', length);
        await using var application = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["Gateway:ServiceName"] = serviceName })));
        using var client = application.CreateClient();

        using var response = await client.GetAsync("/health/ready", CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new HealthResponse(serviceName, "Healthy"),
            await response.Content.ReadFromJsonAsync<HealthResponse>(CancellationToken.None));
    }

    [Fact]
    public async Task Startup_reports_all_failed_service_name_rules()
    {
        await using var application = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["Gateway:ServiceName"] = new string(' ', 65) })));

        var exception = Assert.Throws<OptionsValidationException>(() => application.CreateClient());

        Assert.Equal(
            ["Gateway:ServiceName is required and cannot be whitespace.",
             "Gateway:ServiceName must contain at most 64 characters."],
            exception.Failures);
    }

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Started_gateway_returns_public_health_contract_without_caching(string path)
    {
        await using var application = new WebApplicationFactory<Program>();
        using var client = application.CreateClient();

        using var response = await client.GetAsync(path, CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(
            new HealthResponse("OpenGeoForge", "Healthy"),
            await response.Content.ReadFromJsonAsync<HealthResponse>(CancellationToken.None));
    }

    [Theory]
    [InlineData(HealthStatus.Unhealthy)]
    [InlineData(HealthStatus.Degraded)]
    public async Task Unready_dependency_returns_503_without_exposing_diagnostics(HealthStatus status)
    {
        const string privateDiagnostic = "private-database-password-marker";
        await using var application = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddHealthChecks()
                .AddCheck("dependency", () => new HealthCheckResult(
                    status,
                    privateDiagnostic,
                    new InvalidOperationException(privateDiagnostic),
                    new Dictionary<string, object> { ["connection"] = privateDiagnostic }), tags: ["ready"])));
        using var client = application.CreateClient();

        using var response = await client.GetAsync("/health/ready", CancellationToken.None);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(
            new HealthResponse("OpenGeoForge", status.ToString()),
            await response.Content.ReadFromJsonAsync<HealthResponse>(CancellationToken.None));
        Assert.DoesNotContain(privateDiagnostic, await response.Content.ReadAsStringAsync(CancellationToken.None));

        using var liveness = await client.GetAsync("/health/live", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, liveness.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("this-name-is-deliberately-longer-than-the-sixty-four-character-service-name-limit")]
    public async Task Invalid_configuration_prevents_gateway_startup(string serviceName)
    {
        await using var application = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["Gateway:ServiceName"] = serviceName })));

        Assert.Throws<OptionsValidationException>(() => application.CreateClient());
    }
}
