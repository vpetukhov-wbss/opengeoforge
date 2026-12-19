using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GeoGateway.Api.Features.AccessControl;
using GeoGateway.Api.Features.AccessControl.Authorization;
using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Features.Administration;
using GeoGateway.Api.Features.Administration.Workspaces.Configuration;
using GeoGateway.Api.Features.Catalog;
using GeoGateway.Api.Features.FeatureQueries.Configuration;
using GeoGateway.Api.Infrastructure.Http;
using GeoGateway.Api.Tests.AccessControl.Infrastructure;
using GeoGateway.Api.Tests.Administration.Audit;
using GeoGateway.Api.Tests.Administration.Workspaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using OpenGeoForge.Contracts.Administration.Membership.Models;
using OpenGeoForge.Contracts.Administration.Membership.Requests;
using OpenGeoForge.Contracts.Administration.Workspaces.Models;
using OpenGeoForge.Contracts.Administration.Workspaces.Requests;
using OpenGeoForge.Contracts.Administration.Workspaces.Responses;
using Xunit;

namespace GeoGateway.Api.Tests.Administration.Membership;

internal sealed class WorkspaceMembershipTestFixture(TestTokenIssuer issuer, WebApplicationFactory<Program> application)
{
    internal const string PlatformDelegate = "ogf.admin.platform.delegate";
    internal const string WorkspaceWrite = "ogf.admin.workspace.write";
    internal const string AllLayerScopes = "ogf.layers.read ogf.features.read ogf.maps.read ogf.features.write";
    internal const string PlatformSubject = "membership-platform";
    internal const string WorkspaceAdminSubject = "membership-workspace-admin";
    internal const string MemberSubject = "membership-layer-member";

    private readonly WorkspaceTestHost workspace = new(issuer, application);

    internal static TokenRequest PlatformToken => new()
    {
        Subject = PlatformSubject,
        Scope = WorkspaceTestHost.PlatformRead + " " + WorkspaceTestHost.PlatformWrite + " " + PlatformDelegate + " " + AllLayerScopes
    };

    internal static TokenRequest AdministratorToken => new()
    {
        Subject = WorkspaceAdminSubject,
        Scope = WorkspaceTestHost.WorkspaceRead + " " + WorkspaceWrite + " " + AllLayerScopes
    };

    internal WebApplicationFactory<Program> Secured() => workspace.Secured(useDatabase: true);

    internal HttpClient CreateClient(WebApplicationFactory<Program> host, TokenRequest token)
    {
        var client = host.CreateClient();
        Authorize(client, token);
        return client;
    }

    internal void Authorize(HttpClient client, TokenRequest token) => workspace.Authorize(client, token);

    internal static string At(Guid id) => $"{WorkspaceTestHost.Path}/{id:D}";

    internal static string Members(Guid id) => At(id) + "/members";

    internal static string Member(Guid workspaceId, Guid memberId) => $"{Members(workspaceId)}/{memberId:D}";

    internal static async Task<WorkspaceResponse> CreateWorkspaceAsync(HttpClient client, CancellationToken cancellationToken)
    {
        using var created = await client.PostAsJsonAsync(WorkspaceTestHost.Path, new WorkspaceMetadata
        {
            Slug = $"membership-{Guid.NewGuid():N}",
            DisplayName = "Membership fixture"
        }, cancellationToken);
        return await ExpectJsonAsync<WorkspaceResponse>(created, HttpStatusCode.Created, cancellationToken);
    }

    internal static async Task<WorkspaceResponse> SetPausedAsync(HttpClient client, WorkspaceResponse workspace, bool paused,
        CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync(At(workspace.Id) + (paused ? "/pause" : "/resume"),
            new SetWorkspaceStateRequest { Version = workspace.Version }, cancellationToken);
        var updated = await ExpectJsonAsync<WorkspaceResponse>(response, HttpStatusCode.OK, cancellationToken);
        Assert.Equal(paused ? WorkspaceState.Paused : WorkspaceState.Active, updated.State);
        return updated;
    }

    internal static CreateWorkspaceMemberRequest NewMember(string subject, WorkspaceMemberRole role = WorkspaceMemberRole.Member) => new()
    {
        Issuer = TestTokenIssuer.Issuer,
        Subject = subject,
        Role = role
    };

    internal static async Task<WorkspaceMember> AddMemberAsync(HttpClient client, Guid workspaceId,
        CreateWorkspaceMemberRequest request, CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync(Members(workspaceId), request, cancellationToken);
        var member = await ExpectJsonAsync<WorkspaceMember>(response, HttpStatusCode.Created, cancellationToken);
        Assert.NotEqual(Guid.Empty, member.Id);
        Assert.Equal(request.Issuer, member.Issuer);
        Assert.Equal(request.Subject, member.Subject);
        Assert.Equal(request.Role, member.Role);
        using var wire = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(request.Role == WorkspaceMemberRole.Member ? "member" : "administrator", wire.RootElement.GetProperty("role").GetString());
        return member;
    }

    internal static async Task ExpectAsync(HttpClient client, HttpMethod method, string path, HttpStatusCode status,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        using var response = await client.SendAsync(request, cancellationToken);
        await ExpectStatusAsync(response, status, cancellationToken);
    }

    internal static async Task<T> ExpectJsonAsync<T>(HttpResponseMessage response, HttpStatusCode status,
        CancellationToken cancellationToken)
    {
        await ExpectStatusAsync(response, status, cancellationToken);
        return Assert.IsType<T>(await response.Content.ReadFromJsonAsync<T>(cancellationToken));
    }

    internal static async Task ExpectStatusAsync(HttpResponseMessage response, HttpStatusCode status, CancellationToken cancellationToken)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        if ((int)status >= 400)
        {
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken);
            Assert.NotNull(problem);
            Assert.True(problem.Extensions.ContainsKey("traceId"));
            if (status is HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
            {
                Assert.Null(problem.Detail);
            }
        }
    }

    internal static async Task<NpgsqlConnection> OpenAsync(string username, string passwordVariable, CancellationToken cancellationToken)
    {
        var file = Environment.GetEnvironmentVariable(passwordVariable) ?? throw new InvalidOperationException("The private database fixture is required.");
        var configuration = new NpgsqlConnectionStringBuilder
        {
            Host = WorkspaceTestHost.DatabaseHost,
            Port = WorkspaceTestHost.DatabasePort,
            Database = "opengeoforge",
            Username = username,
            Password = (await File.ReadAllTextAsync(file, cancellationToken)).Trim(),
            SslMode = SslMode.Disable,
            GssEncryptionMode = GssEncryptionMode.Disable,
            Pooling = false,
            Timeout = 5
        };
        var connection = new NpgsqlConnection(configuration.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    internal static Task<NpgsqlConnection> OpenOwnerAsync(CancellationToken cancellationToken) =>
        OpenAsync("opengeoforge_bootstrap", AuditDatabaseFactAttribute.PasswordFileVariable, cancellationToken);

    internal static async Task<MembershipTestLayer> SeedLayerAsync(NpgsqlConnection owner, Guid workspaceId, CancellationToken cancellationToken)
    {
        var layer = new MembershipTestLayer(workspaceId, $"membership-{Guid.NewGuid():N}");
        await using var insert = new NpgsqlCommand(
            "INSERT INTO workspace_directory.workspace_layers (layer_id, workspace_id) VALUES (@layer, @workspace)", owner);
        insert.Parameters.AddWithValue("layer", layer.Id);
        insert.Parameters.AddWithValue("workspace", layer.WorkspaceId);
        Assert.Equal(1, await insert.ExecuteNonQueryAsync(cancellationToken));
        return layer;
    }

    internal async Task<WebApplication> StartLayerProbesAsync(CancellationToken cancellationToken)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddOptions<FeatureQueryOptions>();
        builder.Services.AddSingleton<PublishedLayerCatalog>();
        builder.Services.AddPublicApi();
        builder.Services.AddAccessControl();
        builder.Services.AddAdministration();
        builder.Services.Configure<AccessControlOptions>(options =>
        {
            options.Enabled = true;
            options.Issuer = TestTokenIssuer.Issuer;
            options.Audience = TestTokenIssuer.Audience;
            options.SigningKeysFile = issuer.PublicKeysPath;
            options.TenantId = "tenant-a";
        });
        builder.Services.Configure<WorkspaceDirectoryOptions>(options =>
        {
            options.Enabled = true;
            options.Host = WorkspaceTestHost.DatabaseHost;
            options.Port = WorkspaceTestHost.DatabasePort;
            options.PasswordFile = Environment.GetEnvironmentVariable(WorkspaceTestHost.DirectoryPasswordVariable)!;
            options.UseTls = false;
        });
        var app = builder.Build();
        app.UsePublicApiErrors();
        app.UseAccessControl();
        // These test-only routes exercise the production layer policy without publishing workspace data.
        app.MapGet("/api/v1/membership-probe/{layerId}", () => TypedResults.NoContent()).WithLayerAccess(LayerOperation.Query);
        app.MapGet("/maps/membership-probe/{layerId}", () => TypedResults.NoContent()).WithLayerAccess(LayerOperation.Render);
        app.MapPut("/api/v1/membership-probe/{layerId}", () => TypedResults.NoContent()).WithLayerAccess(LayerOperation.Edit);
        try
        {
            await app.StartAsync(cancellationToken);
            return app;
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }
}
