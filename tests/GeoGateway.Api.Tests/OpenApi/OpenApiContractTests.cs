using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GeoGateway.Api.Tests.OpenApi;

public sealed class OpenApiContractTests(WebApplicationFactory<Program> application)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Versioned_document_contains_only_the_published_application_operations()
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
        Assert.False(root.TryGetProperty("security", out _)); // Deliberate anonymous reference host.
        Assert.Equal("bearer", root.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer").GetProperty("scheme").GetString());
        foreach (var path in paths.EnumerateObject())
        {
            foreach (var operation in path.Value.EnumerateObject())
            {
                foreach (var status in new[] { "401", "403", "429", "504" })
                {
                    Assert.Contains("application/problem+json", operation.Value.GetProperty("responses").GetProperty(status).GetRawText());
                }
            }
        }
        Assert.Equal([
            "/api/v1/admin/audit", "/api/v1/admin/context", "/api/v1/admin/limits", "/api/v1/admin/services", "/api/v1/admin/workspaces", "/api/v1/admin/workspaces/{workspaceId}",
            "/api/v1/admin/workspaces/{workspaceId}/audit", "/api/v1/admin/workspaces/{workspaceId}/layers", "/api/v1/admin/workspaces/{workspaceId}/layers/{layerId}",
            "/api/v1/admin/workspaces/{workspaceId}/layers/{layerId}/grants",
            "/api/v1/admin/workspaces/{workspaceId}/layers/{layerId}/grants/{memberId}/{operation}",
            "/api/v1/admin/workspaces/{workspaceId}/layers/{layerId}/publish", "/api/v1/admin/workspaces/{workspaceId}/layers/{layerId}/withdraw",
            "/api/v1/admin/workspaces/{workspaceId}/members", "/api/v1/admin/workspaces/{workspaceId}/members/{memberId}",
            "/api/v1/admin/workspaces/{workspaceId}/pause", "/api/v1/admin/workspaces/{workspaceId}/resume",
            "/api/v1/features/{layerId}", "/api/v1/features/{layerId}/{featureId}",
            "/api/v1/identify/{layerId}", "/api/v1/layers", "/api/v1/layers/{layerId}", "/api/v1/workspace-layers/{layerId}/permissions",
            "/api/v1/workspaces/{workspaceId}/layers", "/maps/wms"
        ], paths.EnumerateObject().Select(path => path.Name).Order());
        var adminContext = paths.GetProperty("/api/v1/admin/context").GetProperty("get");
        Assert.Equal("GetAdminContext", adminContext.GetProperty("operationId").GetString());
        Assert.True(adminContext.GetProperty("security")[0].TryGetProperty("Bearer", out _));
        Assert.Contains("AdminContextResponse", adminContext.GetProperty("responses").GetProperty("200").GetRawText());
        foreach (var path in new[] { "/api/v1/admin/audit", "/api/v1/admin/workspaces/{workspaceId}/audit" })
        {
            var audit = paths.GetProperty(path).GetProperty("get");
            Assert.True(audit.GetProperty("security")[0].TryGetProperty("Bearer", out _));
            Assert.Contains("AdministrativeAuditResponse", audit.GetProperty("responses").GetProperty("200").GetRawText());
            Assert.Contains(audit.GetProperty("parameters").EnumerateArray(), parameter =>
                parameter.GetProperty("name").GetString() == "before" && parameter.GetProperty("schema").GetProperty("type").GetString() == "string");
        }
        var services = paths.GetProperty("/api/v1/admin/services").GetProperty("get");
        var limits = paths.GetProperty("/api/v1/admin/limits").GetProperty("get");
        Assert.True(services.GetProperty("security")[0].TryGetProperty("Bearer", out _));
        Assert.True(limits.GetProperty("security")[0].TryGetProperty("Bearer", out _));
        Assert.Contains("PlatformServicesResponse", services.GetProperty("responses").GetProperty("200").GetRawText());
        Assert.Contains("PlatformLimitsResponse", limits.GetProperty("responses").GetProperty("200").GetRawText());
        VerifyWorkspaceOperations(paths);
        VerifyWorkspaceMembershipOperations(paths);
        VerifyWorkspaceLayerOperations(paths);
        var map = paths.GetProperty("/maps/wms").GetProperty("get");
        Assert.Equal("binary", map.GetProperty("responses").GetProperty("200").GetProperty("content").GetProperty("image/png").GetProperty("schema").GetProperty("format").GetString());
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
        foreach (var path in new[] { "/api/v1/features/{layerId}", "/api/v1/features/{layerId}/{featureId}", "/api/v1/identify/{layerId}" })
        {
            var operation = paths.GetProperty(path).GetProperty("get");
            Assert.Contains("application/geo+json", operation.GetProperty("responses").GetProperty("200").GetRawText());
            foreach (var status in new[] { "400", "404", "422", "500", "503", "504" })
            {
                Assert.Contains("application/problem+json", operation.GetProperty("responses").GetProperty(status).GetRawText());
            }
        }
        var parameter = detail.GetProperty("parameters")[0];
        Assert.Equal("layerId", parameter.GetProperty("name").GetString());
        Assert.True(parameter.GetProperty("required").GetBoolean());
        Assert.Equal(64, parameter.GetProperty("schema").GetProperty("maxLength").GetInt32());
        Assert.Equal(["Point", "LineString", "Polygon"], root.GetProperty("components").GetProperty("schemas")
            .GetProperty("LayerGeometryType").GetProperty("enum").EnumerateArray().Select(value => value.GetString()));
        var schemas = root.GetProperty("components").GetProperty("schemas");
        var adminContextProperties = schemas.GetProperty("AdminContextResponse").GetProperty("properties");
        Assert.Equal("boolean", adminContextProperties.GetProperty("canReadPlatform").GetProperty("type").GetString());
        Assert.Equal("boolean", adminContextProperties.GetProperty("canWritePlatform").GetProperty("type").GetString());
        Assert.Equal("boolean", adminContextProperties.GetProperty("canDelegatePlatform").GetProperty("type").GetString());
        Assert.Equal("string", adminContextProperties.GetProperty("workspaceIds").GetProperty("items").GetProperty("type").GetString());
        Assert.Equal(["active", "paused"], schemas.GetProperty("WorkspaceState").GetProperty("enum").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal(["member", "administrator"], schemas.GetProperty("WorkspaceMemberRole").GetProperty("enum").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal(["draft", "published"], schemas.GetProperty("WorkspaceLayerPublicationState").GetProperty("enum").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal("integer", schemas.GetProperty("LayerMetadata").GetProperty("properties").GetProperty("dimensions").GetProperty("type").GetString());
        Assert.Equal("number", schemas.GetProperty("LayerBounds").GetProperty("properties").GetProperty("west").GetProperty("type").GetString());
        Assert.Contains("type", schemas.GetProperty("GeoJsonFeature").GetProperty("required").EnumerateArray().Select(value => value.GetString()));
        Assert.Contains("type", schemas.GetProperty("GeoJsonFeatureCollection").GetProperty("required").EnumerateArray().Select(value => value.GetString()));
        var polygonPosition = schemas.GetProperty("GeoJsonGeometryPolygonGeometry").GetProperty("properties")
            .GetProperty("coordinates").GetProperty("items").GetProperty("items");
        Assert.Equal(2, polygonPosition.GetProperty("maxItems").GetInt32());
        Assert.Equal("number", polygonPosition.GetProperty("items").GetProperty("type").GetString());
        var featureParameters = paths.GetProperty("/api/v1/features/{layerId}").GetProperty("get").GetProperty("parameters");
        Assert.True(featureParameters.EnumerateArray().Single(parameter => parameter.GetProperty("name").GetString() == "bbox").GetProperty("required").GetBoolean());
        foreach (var name in new[] { "ProblemDetails", "HttpValidationProblemDetails" })
        {
            Assert.Equal("string", schemas.GetProperty(name).GetProperty("properties").GetProperty("traceId").GetProperty("type").GetString());
        }
        foreach (var forbidden in new[] { "18888", "geoserver", "reference_postgis", "rendering.", "password" })
        {
            Assert.DoesNotContain(forbidden, root.GetRawText(), StringComparison.OrdinalIgnoreCase);
        }
    }

    private static void VerifyWorkspaceOperations(JsonElement paths)
    {
        const string directory = "/api/v1/admin/workspaces";
        const string detail = directory + "/{workspaceId}";
        foreach (var (path, method, operationId) in new[]
        {
            (directory, "get", "ListWorkspaces"), (detail, "get", "GetWorkspace"), (directory, "post", "CreateWorkspace"),
            (detail, "put", "UpdateWorkspace"), (detail + "/pause", "post", "PauseWorkspace"), (detail + "/resume", "post", "ResumeWorkspace")
        })
        {
            var operation = paths.GetProperty(path).GetProperty(method);
            Assert.Equal(operationId, operation.GetProperty("operationId").GetString());
            Assert.True(operation.GetProperty("security")[0].TryGetProperty("Bearer", out _));
            var responses = operation.GetProperty("responses");
            Assert.Contains(operationId == "ListWorkspaces" ? "WorkspaceListResponse" : "WorkspaceResponse",
                responses.GetProperty(operationId == "CreateWorkspace" ? "201" : "200").GetRawText());
            if (method != "get")
            {
                Assert.Contains("application/json", operation.GetProperty("requestBody").GetRawText());
                Assert.Contains("application/problem+json", responses.GetProperty("409").GetRawText());
            }
        }
        var parameters = paths.GetProperty(directory).GetProperty("get").GetProperty("parameters").EnumerateArray();
        var limit = parameters.Single(parameter => parameter.GetProperty("name").GetString() == "limit");
        Assert.Equal(100, limit.GetProperty("schema").GetProperty("maximum").GetInt32());
    }

    private static void VerifyWorkspaceMembershipOperations(JsonElement paths)
    {
        const string workspace = "/api/v1/admin/workspaces/{workspaceId}";
        const string members = workspace + "/members";
        const string grants = workspace + "/layers/{layerId}/grants";
        const string grantOperation = grants + "/{memberId}/{operation}";
        foreach (var (path, method, operationId, status) in new[]
        {
            (members, "get", "ListWorkspaceMembers", "200"),
            (members, "post", "AddWorkspaceMember", "201"),
            (members + "/{memberId}", "delete", "RevokeWorkspaceMember", "204"),
            (grants, "get", "ListWorkspaceLayerGrants", "200"),
            (grantOperation, "put", "GrantWorkspaceLayerOperation", "204"),
            (grantOperation, "delete", "RevokeWorkspaceLayerOperation", "204"),
            ("/api/v1/workspace-layers/{layerId}/permissions", "get", "GetEffectiveWorkspaceLayerPermissions", "200")
        })
        {
            var operation = paths.GetProperty(path).GetProperty(method);
            Assert.Equal(operationId, operation.GetProperty("operationId").GetString());
            Assert.True(operation.GetProperty("security")[0].TryGetProperty("Bearer", out _));
            Assert.True(operation.GetProperty("responses").TryGetProperty(status, out _));
            if (method == "post")
            {
                Assert.Contains("CreateWorkspaceMemberRequest", operation.GetProperty("requestBody").GetRawText());
            }
        }
    }

    private static void VerifyWorkspaceLayerOperations(JsonElement paths)
    {
        const string catalogue = "/api/v1/admin/workspaces/{workspaceId}/layers";
        const string layer = catalogue + "/{layerId}";
        foreach (var (path, method, operationId, status) in new[]
        {
            (catalogue, "get", "ListWorkspaceLayers", "200"),
            (catalogue, "post", "RegisterWorkspaceLayer", "201"),
            (layer, "get", "GetWorkspaceLayer", "200"),
            (layer, "put", "UpdateWorkspaceLayer", "200"),
            (layer + "/publish", "post", "PublishWorkspaceLayer", "200"),
            (layer + "/withdraw", "post", "WithdrawWorkspaceLayer", "200"),
            ("/api/v1/workspaces/{workspaceId}/layers", "get", "ListPublishedWorkspaceLayers", "200")
        })
        {
            var operation = paths.GetProperty(path).GetProperty(method);
            Assert.Equal(operationId, operation.GetProperty("operationId").GetString());
            Assert.True(operation.GetProperty("security")[0].TryGetProperty("Bearer", out _));
            Assert.True(operation.GetProperty("responses").TryGetProperty(status, out _));
            if (method != "get")
            {
                Assert.Contains("application/json", operation.GetProperty("requestBody").GetRawText());
            }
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
