using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Tests.AccessControl.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using OpenGeoForge.Contracts.Administration.Responses;
using Xunit;

namespace GeoGateway.Api.Tests.Administration;

public sealed class AdminContextHttpTests(TestTokenIssuer issuer, WebApplicationFactory<Program> application)
    : IClassFixture<TestTokenIssuer>, IClassFixture<WebApplicationFactory<Program>>
{
    private const string ContextPath = "/api/v1/admin/context";
    private const string PlatformRead = "ogf.admin.platform.read";
    private const string PlatformWrite = "ogf.admin.platform.write";
    private const string WorkspaceRead = "ogf.admin.workspace.read";
    private const string WorkspaceAdminClaim = "ogf_workspace_admin";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Admin_context_requires_a_trusted_token_in_each_profile(bool secured)
    {
        await using var host = secured ? Secured() : application.WithWebHostBuilder(_ => { });
        using var client = host.CreateClient();
        using var anonymous = await client.GetAsync(ContextPath, CancellationToken.None);
        await AssertDenied(anonymous, HttpStatusCode.Unauthorized, "authentication-required");
        Assert.Equal("Bearer", anonymous.Headers.WwwAuthenticate.Single().Scheme);

        var token = issuer.Create(new TokenRequest
        {
            Scope = PlatformRead,
            Audience = secured ? "different-api" : TestTokenIssuer.Audience
        });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var untrusted = await client.GetAsync(ContextPath, CancellationToken.None);
        await AssertDenied(untrusted, HttpStatusCode.Unauthorized, "authentication-required");
    }

    [Theory]
    [InlineData(PlatformRead, true, false)]
    [InlineData(PlatformWrite, false, true)]
    [InlineData(WorkspaceRead, false, false)]
    [InlineData(PlatformRead + " " + PlatformWrite + " " + WorkspaceRead, true, true)]
    public async Task Context_returns_only_explicit_platform_and_workspace_capabilities(string scope, bool canReadPlatform, bool canWritePlatform)
    {
        await using var host = Secured();
        using var client = host.CreateClient();
        Authorize(client, new TokenRequest
        {
            Scope = scope,
            ExtraClaims = new() { [WorkspaceAdminClaim] = new[] { "workspace-b", "workspace-a", "workspace-b" } }
        });

        using var response = await client.GetAsync(ContextPath, CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var context = await response.Content.ReadFromJsonAsync<AdminContextResponse>(CancellationToken.None);
        Assert.NotNull(context);
        Assert.Equal(canReadPlatform, context.CanReadPlatform);
        Assert.Equal(canWritePlatform, context.CanWritePlatform);
        string[] expectedWorkspaces = scope.Contains(WorkspaceRead, StringComparison.Ordinal) ? ["workspace-a", "workspace-b"] : [];
        Assert.Equal(expectedWorkspaces, context.WorkspaceIds);
        Assert.Empty(context.WorkspaceNames);
        Assert.False(context.CanWriteWorkspace);
        Assert.Null(context.PlatformGrantScopes);
    }

    [Fact]
    public async Task Platform_delegation_exposes_only_the_matching_operation_scopes()
    {
        await using var host = Secured();
        using var client = host.CreateClient();
        Authorize(client, new TokenRequest { Scope = "ogf.admin.platform.delegate ogf.features.read ogf.maps.read" });

        var context = await client.GetFromJsonAsync<AdminContextResponse>(ContextPath, CancellationToken.None);
        Assert.NotNull(context);
        Assert.True(context.CanDelegatePlatform);
        Assert.NotNull(context.PlatformGrantScopes);
        Assert.True(context.PlatformGrantScopes.Query);
        Assert.True(context.PlatformGrantScopes.Render);
        Assert.False(context.PlatformGrantScopes.Discover);
        Assert.False(context.PlatformGrantScopes.Edit);
        Assert.Empty(context.WorkspaceIds);
    }

    [Theory]
    [InlineData("ogf.layers.read", null)]
    [InlineData("ogf.admin.platform.read.more", "service-client")]
    [InlineData("OGF.admin.platform.read", null)]
    [InlineData(WorkspaceRead, null)]
    public async Task Roles_and_request_parameters_do_not_grant_administrative_access(string scope, string? clientId)
    {
        await using var host = Secured();
        using var client = host.CreateClient();
        Authorize(client, new TokenRequest { Scope = scope, ClientId = clientId, ExtraClaims = new() { ["role"] = "super-admin" } });
        client.DefaultRequestHeaders.Add("X-Workspace-Id", "workspace-a");

        using var response = await client.GetAsync(ContextPath + "?workspaceId=workspace-a", CancellationToken.None);

        await AssertDenied(response, HttpStatusCode.Forbidden, "access-denied");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("tenant-b")]
    public async Task The_deployment_tenant_must_match_the_signed_token(string? tenant)
    {
        await using var host = Secured();
        using var client = host.CreateClient();
        Authorize(client, new TokenRequest { Scope = PlatformRead, Tenant = tenant });
        client.DefaultRequestHeaders.Add("X-Tenant-Id", "tenant-a");

        using var response = await client.GetAsync(ContextPath, CancellationToken.None);

        await AssertDenied(response, HttpStatusCode.Forbidden, "access-denied");
    }

    [Fact]
    public async Task A_workspace_grant_must_be_a_bounded_exact_identifier()
    {
        await using var host = Secured();
        using var client = host.CreateClient();
        object[] invalidGrants =
        [
            new[] { "workspace-a", "*" }, new[] { "Workspace-A" }, new[] { new string('a', 65) },
            Enumerable.Repeat("workspace-a", 65).ToArray(), new[] { 123 }
        ];

        foreach (var grants in invalidGrants)
        {
            Authorize(client, new TokenRequest
            {
                Scope = PlatformRead + " " + WorkspaceRead,
                ExtraClaims = new() { [WorkspaceAdminClaim] = grants }
            });
            using var response = await client.GetAsync(ContextPath, CancellationToken.None);
            await AssertDenied(response, HttpStatusCode.Forbidden, "access-denied");
        }
    }

    [Fact]
    public async Task Administrative_capabilities_do_not_supply_layer_grants()
    {
        await using var host = Secured();
        using var client = host.CreateClient();
        Authorize(client, new TokenRequest { Scope = PlatformRead + " ogf.layers.read", Layers = [] });

        using var context = await client.GetAsync(ContextPath, CancellationToken.None);
        using var layer = await client.GetAsync("/api/v1/layers/reference-points", CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, context.StatusCode);
        await AssertDenied(layer, HttpStatusCode.Forbidden, "access-denied");
    }

    private void Authorize(HttpClient client, TokenRequest token) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create(token));

    private WebApplicationFactory<Program> Secured() => application.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        services.Configure<AccessControlOptions>(options =>
        {
            options.Enabled = true;
            options.Issuer = TestTokenIssuer.Issuer;
            options.Audience = TestTokenIssuer.Audience;
            options.SigningKeysFile = issuer.PublicKeysPath;
            options.TenantId = "tenant-a";
        })));

    private static async Task AssertDenied(HttpResponseMessage response, HttpStatusCode status, string problemCode)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(CancellationToken.None);
        Assert.NotNull(problem);
        Assert.Equal("urn:opengeoforge:problem:" + problemCode, problem.Type);
        Assert.Equal(response.RequestMessage?.RequestUri?.AbsolutePath, problem.Instance);
        Assert.True(problem.Extensions.ContainsKey("traceId"));
        Assert.Null(problem.Detail);
    }
}
