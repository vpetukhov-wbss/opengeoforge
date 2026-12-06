using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GeoGateway.Api.Tests;

public sealed class OpenApiContractTests(WebApplicationFactory<Program> application)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Versioned_document_contains_typed_catalogue_operations_and_errors_only()
    {
        using var client = application.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/openapi/v1.json");
        request.Headers.Host = "localhost:18888";
        using var response = await client.SendAsync(request, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(CancellationToken.None));
        var root = document.RootElement;

        Assert.StartsWith("3.1.", root.GetProperty("openapi").GetString());
        Assert.Equal("v1", root.GetProperty("info").GetProperty("version").GetString());
        Assert.Equal("/", root.GetProperty("servers")[0].GetProperty("url").GetString());
        var paths = root.GetProperty("paths");
        Assert.Equal(["/api/v1/layers", "/api/v1/layers/{layerId}"], paths.EnumerateObject().Select(path => path.Name).Order());
        var list = paths.GetProperty("/api/v1/layers").GetProperty("get");
        var detail = paths.GetProperty("/api/v1/layers/{layerId}").GetProperty("get");
        Assert.Equal("ListLayers", list.GetProperty("operationId").GetString());
        Assert.Equal("GetLayer", detail.GetProperty("operationId").GetString());
        Assert.Contains("LayerListResponse", list.GetProperty("responses").GetProperty("200").GetRawText());
        Assert.Contains("LayerMetadata", detail.GetProperty("responses").GetProperty("200").GetRawText());
        foreach (var operation in new[] { list, detail })
        {
            Assert.Contains("application/problem+json", operation.GetProperty("responses").GetProperty("400").GetRawText());
            Assert.Contains("application/problem+json", operation.GetProperty("responses").GetProperty("500").GetRawText());
        }
        Assert.Contains("ProblemDetails", detail.GetProperty("responses").GetProperty("404").GetRawText());
        var parameter = detail.GetProperty("parameters")[0];
        Assert.Equal("layerId", parameter.GetProperty("name").GetString());
        Assert.True(parameter.GetProperty("required").GetBoolean());
        Assert.Equal(64, parameter.GetProperty("schema").GetProperty("maxLength").GetInt32());
        Assert.Equal(["Point", "LineString", "Polygon"], root.GetProperty("components").GetProperty("schemas")
            .GetProperty("LayerGeometryType").GetProperty("enum").EnumerateArray().Select(value => value.GetString()));
        var schemas = root.GetProperty("components").GetProperty("schemas");
        Assert.Equal("integer", schemas.GetProperty("LayerMetadata").GetProperty("properties").GetProperty("dimensions").GetProperty("type").GetString());
        Assert.Equal("number", schemas.GetProperty("LayerBounds").GetProperty("properties").GetProperty("west").GetProperty("type").GetString());
        foreach (var name in new[] { "ProblemDetails", "HttpValidationProblemDetails" })
        {
            Assert.Equal("string", schemas.GetProperty(name).GetProperty("properties").GetProperty("traceId").GetProperty("type").GetString());
        }
        foreach (var forbidden in new[] { "18888", "geoserver", "reference_postgis", "rendering.", "password" })
        {
            Assert.DoesNotContain(forbidden, root.GetRawText(), StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Unexpected_exceptions_return_a_safe_problem_instead_of_dependency_diagnostics()
    {
        const string privateMarker = "private-connection-password-marker";
        await using var failingApplication = application.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.Configure<OpenApiOptions>("v1", options => options.AddDocumentTransformer((_, _, _) =>
                throw new InvalidOperationException(privateMarker)))));
        using var client = failingApplication.CreateClient();
        using var response = await client.GetAsync("/openapi/v1.json", CancellationToken.None);
        var content = await response.Content.ReadAsStringAsync(CancellationToken.None);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain(privateMarker, content);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(CancellationToken.None);
        Assert.NotNull(problem);
        Assert.Equal("An unexpected error occurred.", problem.Title);
        Assert.Null(problem.Detail);
    }
}
