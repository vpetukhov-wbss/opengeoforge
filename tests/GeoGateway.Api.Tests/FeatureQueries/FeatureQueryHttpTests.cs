using System.Net;
using System.Net.Http.Json;
using GeoGateway.Api.Features.FeatureQueries.Configuration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using OpenGeoForge.Contracts.Catalog.Responses;
using Xunit;

namespace GeoGateway.Api.Tests.FeatureQueries;

public sealed class FeatureQueryHttpTests(WebApplicationFactory<Program> application)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [InlineData("/api/v1/features/reference-points")]
    [InlineData("/api/v1/features/reference-points?bbox=23,42,24,43&filter=INCLUDE")]
    [InlineData("/api/v1/features/reference-points?bbox=23,42,24,43&limit=101")]
    [InlineData("/api/v1/features/reference-points/not-a-uuid")]
    [InlineData("/api/v1/identify/reference-points?bbox=23,42,24,43")]
    public async Task Invalid_input_is_rejected_before_disabled_database_access(string path)
    {
        using var client = application.CreateClient();
        using var response = await client.GetAsync(path, CancellationToken.None);
        var problem = await ReadProblem(response, HttpStatusCode.BadRequest);
        Assert.Equal("urn:opengeoforge:problem:invalid-feature-query", problem.Type);
    }

    [Theory]
    [InlineData("/api/v1/features/reference-points?bbox=23,42,24,43")]
    [InlineData("/api/v1/features/reference-points/00000000-0000-4000-8000-000000000001")]
    [InlineData("/api/v1/identify/reference-points?bbox=23,42,24,43&longitude=23.5&latitude=42.5&radiusMeters=100")]
    public async Task Missing_configuration_is_explicitly_unavailable(string path)
    {
        using var client = application.CreateClient();
        using var response = await client.GetAsync(path, CancellationToken.None);
        var problem = await ReadProblem(response, HttpStatusCode.ServiceUnavailable);
        Assert.Null(problem.Detail);
        Assert.Equal("urn:opengeoforge:problem:feature-query-unavailable", problem.Type);
    }

    [Fact]
    public async Task Unpublished_layer_is_not_found_before_database_access()
    {
        using var client = application.CreateClient();
        using var response = await client.GetAsync("/api/v1/features/unpublished?bbox=23,42,24,43", CancellationToken.None);
        var problem = await ReadProblem(response, HttpStatusCode.NotFound);
        Assert.Equal("urn:opengeoforge:problem:layer-not-found", problem.Type);
    }

    [Fact]
    public async Task Configured_query_delivery_is_advertised_without_claiming_render_or_edit()
    {
        var secretPath = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(secretPath, "synthetic-test-password", CancellationToken.None);
            await using var configured = application.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
                services.Configure<FeatureQueryOptions>(options =>
                {
                    options.Enabled = true; options.Host = "127.0.0.1"; options.Port = 1; options.PasswordFile = secretPath;
                })));
            using var client = configured.CreateClient();
            var catalog = await client.GetFromJsonAsync<LayerListResponse>("/api/v1/layers", CancellationToken.None);
            Assert.NotNull(catalog);
            Assert.All(catalog.Layers, layer =>
            {
                Assert.True(layer.Delivery.GeoJson);
                Assert.True(layer.Permissions.Query);
                Assert.False(layer.Permissions.Render);
                Assert.False(layer.Permissions.Edit);
            });
            using var unavailable = await client.GetAsync("/api/v1/features/reference-points?bbox=23,42,24,43", CancellationToken.None);
            var problem = await ReadProblem(unavailable, HttpStatusCode.ServiceUnavailable);
            Assert.Null(problem.Detail);
            var content = await unavailable.Content.ReadAsStringAsync(CancellationToken.None);
            Assert.DoesNotContain("127.0.0.1", content);
            Assert.DoesNotContain("synthetic-test-password", content);
        }
        finally
        {
            File.Delete(secretPath);
        }
    }

    private static async Task<ProblemDetails> ReadProblem(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(CancellationToken.None);
        Assert.NotNull(problem);
        Assert.Equal((int)status, problem.Status);
        Assert.True(problem.Extensions.ContainsKey("traceId"));
        return problem;
    }
}
