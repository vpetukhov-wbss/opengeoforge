using System.Net;
using System.Net.Http.Json;
using GeoGateway.Api.Tests.AccessControl.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace GeoGateway.Api.Tests.Administration.Workspaces;

public sealed class WorkspaceDirectoryHttpTests(TestTokenIssuer issuer, WebApplicationFactory<Program> application)
    : IClassFixture<TestTokenIssuer>, IClassFixture<WebApplicationFactory<Program>>
{
    private const string WorkspaceId = "53272910-3171-41b6-9e97-4c2512695849";
    private const string Detail = WorkspaceTestHost.Path + "/" + WorkspaceId;
    private readonly WorkspaceTestHost fixture = new(issuer, application);

    [Theory]
    [InlineData("GET", WorkspaceTestHost.Path, WorkspaceTestHost.PlatformWrite)]
    [InlineData("GET", Detail, WorkspaceTestHost.WorkspaceRead)]
    [InlineData("POST", WorkspaceTestHost.Path, WorkspaceTestHost.PlatformRead)]
    [InlineData("PUT", Detail, WorkspaceTestHost.PlatformRead)]
    [InlineData("POST", Detail + "/pause", WorkspaceTestHost.WorkspaceRead)]
    [InlineData("POST", Detail + "/resume", WorkspaceTestHost.PlatformWrite + ".other")]
    public async Task Every_operation_requires_its_exact_platform_scope(string method, string path, string scope)
    {
        await using var host = fixture.Secured();
        using var client = host.CreateClient();
        using var anonymousRequest = new HttpRequestMessage(new HttpMethod(method), path);
        using var anonymous = await client.SendAsync(anonymousRequest);
        await AssertDenied(anonymous, HttpStatusCode.Unauthorized, "authentication-required");
        Assert.Equal("Bearer", anonymous.Headers.WwwAuthenticate.Single().Scheme);

        fixture.Authorize(client, new TokenRequest
        {
            Scope = scope,
            ExtraClaims = new() { ["ogf_workspace_admin"] = new[] { WorkspaceId }, ["role"] = "super-admin" }
        });
        using var scopedRequest = new HttpRequestMessage(new HttpMethod(method), path);
        using var forbidden = await client.SendAsync(scopedRequest);
        await AssertDenied(forbidden, HttpStatusCode.Forbidden, "access-denied");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("tenant-b")]
    public async Task Signed_deployment_tenant_is_checked_before_directory_access(string? tenant)
    {
        await using var host = fixture.Secured();
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("X-Tenant-Id", "tenant-a");
        fixture.Authorize(client, new TokenRequest { Scope = WorkspaceTestHost.PlatformRead + " " + WorkspaceTestHost.PlatformWrite, Tenant = tenant });
        using var read = await client.GetAsync(Detail);
        using var write = await client.PostAsJsonAsync(Detail + "/pause", new { version = Guid.NewGuid() });
        await AssertDenied(read, HttpStatusCode.Forbidden, "access-denied");
        await AssertDenied(write, HttpStatusCode.Forbidden, "access-denied");
    }

    [Fact]
    public async Task Reference_catalogue_stays_public_and_workspace_operations_remain_closed_in_the_reference_profile()
    {
        using var client = application.CreateClient();
        using var layer = await client.GetAsync("/api/v1/layers/reference-points");
        Assert.Equal(HttpStatusCode.OK, layer.StatusCode);

        fixture.Authorize(client, new TokenRequest { Scope = WorkspaceTestHost.PlatformRead });
        using var directory = await client.GetAsync(WorkspaceTestHost.Path);
        await AssertDenied(directory, HttpStatusCode.Unauthorized, "authentication-required");
    }

    [Fact]
    public async Task An_authorized_operation_reports_unconfigured_storage_without_diagnostics()
    {
        await using var host = fixture.Secured();
        using var client = host.CreateClient();
        fixture.Authorize(client, new TokenRequest { Scope = WorkspaceTestHost.PlatformRead });
        using var response = await client.GetAsync(WorkspaceTestHost.Path);
        await AssertDenied(response, HttpStatusCode.ServiceUnavailable, "workspace-directory-unavailable");
    }

    [Theory]
    [InlineData("POST", WorkspaceTestHost.Path)]
    [InlineData("PUT", Detail)]
    public async Task Configured_browser_origins_can_preflight_authorized_writes(string method, string path)
    {
        const string origin = "https://console.example.invalid";
        await using var host = fixture.Secured(allowedOrigin: origin);
        using var client = host.CreateClient();
        using var preflight = new HttpRequestMessage(HttpMethod.Options, path);
        preflight.Headers.Add("Origin", origin);
        preflight.Headers.Add("Access-Control-Request-Method", method);
        preflight.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        using var allowed = await client.SendAsync(preflight);
        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
        Assert.Equal(origin, allowed.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Contains(method, allowed.Headers.GetValues("Access-Control-Allow-Methods").Single().Split(',', StringSplitOptions.TrimEntries));
        Assert.False(allowed.Headers.Contains("Access-Control-Allow-Credentials"));

        using var write = new HttpRequestMessage(new HttpMethod(method), path);
        write.Headers.Add("Origin", origin);
        using var denied = await client.SendAsync(write);
        await AssertDenied(denied, HttpStatusCode.Unauthorized, "authentication-required");
        Assert.Contains("Location", denied.Headers.GetValues("Access-Control-Expose-Headers").Single().Split(',', StringSplitOptions.TrimEntries));
    }

    private static async Task AssertDenied(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("urn:opengeoforge:problem:" + code, problem.Type);
        Assert.Equal(response.RequestMessage?.RequestUri?.AbsolutePath, problem.Instance);
        Assert.Null(problem.Detail);
        Assert.True(problem.Extensions.ContainsKey("traceId"));
    }
}
