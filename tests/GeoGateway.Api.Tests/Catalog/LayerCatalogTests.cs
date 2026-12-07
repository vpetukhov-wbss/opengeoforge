using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using OpenGeoForge.Contracts.Catalog.Models;
using OpenGeoForge.Contracts.Catalog.Responses;
using Xunit;

namespace GeoGateway.Api.Tests.Catalog;

public sealed class LayerCatalogTests(WebApplicationFactory<Program> application)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Anonymous_catalogue_returns_only_the_three_published_reference_layers()
    {
        using var client = application.CreateClient();
        using var response = await client.GetAsync("/api/v1/layers", CancellationToken.None);
        var body = await response.Content.ReadFromJsonAsync<LayerListResponse>(CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.NotNull(body);
        Assert.Equal(["reference-points", "reference-lines", "reference-polygons"], body.Layers.Select(layer => layer.Id));
        Assert.Equal([LayerGeometryType.Point, LayerGeometryType.LineString, LayerGeometryType.Polygon],
            body.Layers.Select(layer => layer.GeometryType));
        foreach (var layer in body.Layers)
        {
            Assert.Equal("OGC:CRS84", layer.Crs);
            Assert.Equal(2, layer.Dimensions);
            Assert.InRange(layer.Bounds.West, -180, layer.Bounds.East);
            Assert.InRange(layer.Bounds.South, -90, layer.Bounds.North);
            Assert.Equal(new LayerDeliveryCapabilities { GeoJson = false, Wms = false, Wmts = false, Mvt = false }, layer.Delivery);
            Assert.Equal(new LayerPermissions { Discover = true, Query = false, Render = false, Edit = false }, layer.Permissions);
            Assert.Equal("CC0-1.0", layer.Attribution.License);

            using var detail = await client.GetAsync($"/api/v1/layers/{layer.Id}", CancellationToken.None);
            Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
            Assert.True(detail.Headers.CacheControl?.NoStore);
            Assert.Equal(layer, await detail.Content.ReadFromJsonAsync<LayerMetadata>(CancellationToken.None));
        }
    }

    [Theory]
    [InlineData("unpublished")]
    [InlineData("reference-postgis")]
    [InlineData("a")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task Valid_but_unpublished_ids_return_the_same_safe_not_found_problem(string layerId)
    {
        using var client = application.CreateClient();
        using var response = await client.GetAsync($"/api/v1/layers/{layerId}", CancellationToken.None);
        var problem = await ReadProblem(response, HttpStatusCode.NotFound);

        Assert.Equal("urn:opengeoforge:problem:layer-not-found", problem.Type);
        Assert.Equal("Layer not found", problem.Title);
        Assert.Equal("The requested layer is not available.", problem.Detail);
        Assert.Equal($"/api/v1/layers/{layerId}", problem.Instance);
    }

    [Theory]
    [InlineData("Reference-points")]
    [InlineData("reference_points")]
    [InlineData("a--b")]
    [InlineData("-points")]
    [InlineData("points-")]
    [InlineData("layer.name")]
    [InlineData("слой")]
    [InlineData("name\n")]
    public async Task Invalid_id_syntax_is_rejected_by_a_named_rule(string layerId)
    {
        using var client = application.CreateClient();
        using var response = await client.GetAsync($"/api/v1/layers/{Uri.EscapeDataString(layerId)}", CancellationToken.None);
        var problem = await ReadProblem(response, HttpStatusCode.BadRequest);

        Assert.NotNull(problem);
        Assert.Equal("urn:opengeoforge:problem:invalid-request", problem.Type);
        Assert.Single(problem.Errors["layerId"]);
    }

    [Fact]
    public async Task Invalid_length_and_format_report_both_rules_in_order()
    {
        using var client = application.CreateClient();
        using var response = await client.GetAsync($"/api/v1/layers/{new string('A', 65)}", CancellationToken.None);
        var problem = await ReadProblem(response, HttpStatusCode.BadRequest);

        Assert.NotNull(problem);
        Assert.Equal([
            "A layer ID must contain 1 to 64 characters.",
            "A layer ID must start with a lowercase ASCII letter and contain lowercase letters, digits or single separating hyphens."
        ], problem.Errors["layerId"]);
    }

    [Theory]
    [InlineData("/api/v1/layers?limit=1")]
    [InlineData("/api/v1/layers?cql_filter=INCLUDE")]
    [InlineData("/api/v1/layers/reference-points?bbox=0,0,180,90")]
    [InlineData("/api/v1/layers/reference-points?tenant=other")]
    public async Task Unsupported_query_parameters_are_rejected_instead_of_ignored(string path)
    {
        using var client = application.CreateClient();
        using var response = await client.GetAsync(path, CancellationToken.None);
        var problem = await ReadProblem(response, HttpStatusCode.BadRequest);

        Assert.NotNull(problem);
        Assert.Equal(["Query parameters are not supported by the layer catalogue."], problem.Errors["query"]);
    }

    [Theory]
    [InlineData("/api/v2/layers")]
    [InlineData("/openapi/v2.json")]
    [InlineData("/api/v1/layers/unknown/extra")]
    public async Task Unmapped_requests_return_json_problem_details_even_for_html_accept(string path)
    {
        using var client = application.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Accept.ParseAdd("text/html");
        using var response = await client.SendAsync(request, CancellationToken.None);

        await ReadProblem(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Write_methods_are_not_published_and_do_not_gain_cross_origin_access()
    {
        using var client = application.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/layers");
        request.Headers.Add("Origin", "https://untrusted.invalid");
        using var response = await client.SendAsync(request, CancellationToken.None);

        await ReadProblem(response, HttpStatusCode.MethodNotAllowed);
        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
    }

    private static async Task<HttpValidationProblemDetails> ReadProblem(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(CancellationToken.None);
        Assert.NotNull(problem);
        Assert.Equal((int)status, problem.Status);
        Assert.False(string.IsNullOrWhiteSpace(problem.Title));
        Assert.False(string.IsNullOrWhiteSpace(problem.Type));
        Assert.NotNull(problem.Instance);
        Assert.True(problem.Extensions.ContainsKey("traceId"));
        return problem;
    }
}
