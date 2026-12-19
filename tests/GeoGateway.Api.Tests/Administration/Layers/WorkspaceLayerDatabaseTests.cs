using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using GeoGateway.Api.Features.Administration.Audit;
using GeoGateway.Api.Tests.AccessControl.Infrastructure;
using GeoGateway.Api.Tests.Administration.Membership;
using GeoGateway.Api.Tests.Administration.Workspaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using OpenGeoForge.Contracts.Administration.Layers.Models;
using OpenGeoForge.Contracts.Administration.Layers.Responses;
using OpenGeoForge.Contracts.Administration.Membership.Models;
using OpenGeoForge.Contracts.Catalog.Models;
using OpenGeoForge.Contracts.Catalog.Responses;
using Xunit;
using static GeoGateway.Api.Tests.Administration.Membership.WorkspaceMembershipTestFixture;

namespace GeoGateway.Api.Tests.Administration.Layers;

public sealed class WorkspaceLayerDatabaseTests(TestTokenIssuer issuer, WebApplicationFactory<Program> application)
    : IClassFixture<TestTokenIssuer>, IClassFixture<WebApplicationFactory<Program>>
{
    private const string ReferenceCatalogue = "/api/v1/layers";
    private const string ReferenceLayer = "reference-points";
    private readonly WorkspaceMembershipTestFixture fixture = new(issuer, application);

    [WorkspaceDatabaseFact]
    public async Task Published_metadata_uses_exact_discovery_grants_and_tracks_pause_and_withdrawal()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var cancellation = limit.Token;
        await using var host = fixture.Secured();
        using var platform = fixture.CreateClient(host, PlatformToken);
        using var administrator = fixture.CreateClient(host, AdministratorToken);
        var workspace = await CreateWorkspaceAsync(platform, cancellation);
        var other = await CreateWorkspaceAsync(platform, cancellation);
        var first = NewLayer(workspace.Id);
        var second = NewLayer(workspace.Id);
        var undiscoverable = NewLayer(workspace.Id);
        var foreign = NewLayer(other.Id);

        var firstDraft = await RegisterAsync(platform, first, cancellation);
        var secondDraft = await RegisterAsync(platform, second, cancellation);
        var undiscoverableDraft = await RegisterAsync(platform, undiscoverable, cancellation);
        await RegisterAsync(platform, foreign, cancellation);
        var delegated = await AddMemberAsync(platform, workspace.Id, NewMember(WorkspaceAdminSubject, WorkspaceMemberRole.Administrator), cancellation);
        var member = await AddMemberAsync(platform, workspace.Id, NewMember(MemberSubject), cancellation);
        using var viewer = fixture.CreateClient(host, new TokenRequest
        {
            Subject = MemberSubject,
            Scope = "ogf.layers.read",
            Layers = [ReferenceLayer, first.Id, second.Id, undiscoverable.Id, foreign.Id]
        });
        using var wrongTenant = fixture.CreateClient(host, AdministratorToken with { Tenant = "tenant-b" });

        await ExpectAsync(administrator, HttpMethod.Get, first.Administrative, HttpStatusCode.Forbidden, cancellation);
        foreach (var layer in new[] { first, second, undiscoverable })
        {
            await GrantAsync(platform, layer, delegated.Id, "discover", cancellation);
            await GrantAsync(platform, layer, delegated.Id, "edit", cancellation);
        }
        await GrantAsync(platform, first, member.Id, "discover", cancellation);
        await GrantAsync(platform, second, member.Id, "discover", cancellation);

        await ExpectAsync(wrongTenant, HttpMethod.Get, first.Administrative, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(administrator, HttpMethod.Get, foreign.Administrative, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(viewer, HttpMethod.Get, first.Administrative, HttpStatusCode.Forbidden, cancellation);
        using var adminPage = await administrator.GetAsync(WorkspaceLayerTestResource.AdministrativeList(workspace.Id) + "?limit=1", cancellation);
        var page = await ExpectJsonAsync<WorkspaceLayerListResponse>(adminPage, HttpStatusCode.OK, cancellation);
        Assert.Equal(Assert.Single(page.Layers).LayerId, page.NextCursor);
        using var adminNext = await administrator.GetAsync(WorkspaceLayerTestResource.AdministrativeList(workspace.Id) + $"?limit=2&after={page.NextCursor}", cancellation);
        var tail = await ExpectJsonAsync<WorkspaceLayerListResponse>(adminNext, HttpStatusCode.OK, cancellation);
        Assert.Null(tail.NextCursor);
        Assert.Equal(new[] { first.Id, second.Id, undiscoverable.Id }.Order(StringComparer.Ordinal),
            page.Layers.Concat(tail.Layers).Select(layer => layer.LayerId).Order(StringComparer.Ordinal));

        await ExpectCatalogueNotFoundAsync(viewer, first, cancellation);
        var publishedPath = WorkspaceLayerTestResource.PublishedList(workspace.Id);
        using var drafts = await viewer.GetAsync(publishedPath, cancellation);
        Assert.Empty((await ExpectJsonAsync<WorkspacePublishedLayerPage>(drafts, HttpStatusCode.OK, cancellation)).Layers);

        var published = await PublishAsync(administrator, first, firstDraft.Version, cancellation);
        await PublishAsync(administrator, second, secondDraft.Version, cancellation);
        await PublishAsync(administrator, undiscoverable, undiscoverableDraft.Version, cancellation);
        Assert.Equal(WorkspaceLayerPublicationState.Published, published.State);
        Assert.NotEqual(firstDraft.Version, published.Version);

        using var detail = await viewer.GetAsync(first.PublicMetadata, cancellation);
        var metadata = await ExpectJsonAsync<LayerMetadata>(detail, HttpStatusCode.OK, cancellation);
        Assert.Equal(first.Id, metadata.Id);
        Assert.Equal(published.Settings.Title, metadata.Title);
        Assert.Equal(published.Settings.Description, metadata.Description);
        Assert.Equal("OGC:CRS84", metadata.Crs);
        Assert.Equal(LayerGeometryType.Point, metadata.GeometryType);
        Assert.Equal(2, metadata.Dimensions);
        Assert.Equal(published.Profile.Bounds, metadata.Bounds);
        Assert.Equal(published.Profile.Attribution, metadata.Attribution);
        Assert.Equal(new LayerPermissions { Discover = true, Query = false, Render = false, Edit = false }, metadata.Permissions);
        Assert.Equal(new LayerDeliveryCapabilities { GeoJson = false, Wms = false, Wmts = false, Mvt = false }, metadata.Delivery);
        await ExpectAsync(viewer, HttpMethod.Get, undiscoverable.PublicMetadata, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(viewer, HttpMethod.Get, foreign.PublicMetadata, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(viewer, HttpMethod.Get, WorkspaceLayerTestResource.PublishedList(other.Id), HttpStatusCode.Forbidden, cancellation);

        using var publishedPage = await viewer.GetAsync(publishedPath + "?limit=1", cancellation);
        var visible = await ExpectJsonAsync<WorkspacePublishedLayerPage>(publishedPage, HttpStatusCode.OK, cancellation);
        Assert.Equal(Assert.Single(visible.Layers).Id, visible.NextCursor);
        using var publishedNext = await viewer.GetAsync(publishedPath + $"?limit=1&after={visible.NextCursor}", cancellation);
        var last = await ExpectJsonAsync<WorkspacePublishedLayerPage>(publishedNext, HttpStatusCode.OK, cancellation);
        Assert.Null(last.NextCursor);
        var discovered = visible.Layers.Concat(last.Layers).ToArray();
        Assert.Equal(new[] { first.Id, second.Id }.Order(StringComparer.Ordinal), discovered.Select(layer => layer.Id));
        Assert.Equal(metadata, Assert.Single(discovered, layer => layer.Id == first.Id));

        var paused = await SetPausedAsync(platform, workspace, paused: true, cancellation);
        await ExpectAsync(viewer, HttpMethod.Get, first.PublicMetadata, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(viewer, HttpMethod.Get, publishedPath, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(administrator, HttpMethod.Get, first.Administrative, HttpStatusCode.Forbidden, cancellation);
        using var pausedMutation = await administrator.PutAsJsonAsync(first.Administrative,
            new { published.Version, settings = Settings("Change during pause") }, cancellation);
        await ExpectStatusAsync(pausedMutation, HttpStatusCode.Conflict, cancellation);
        await SetPausedAsync(platform, paused, paused: false, cancellation);
        await ExpectAsync(viewer, HttpMethod.Get, first.PublicMetadata, HttpStatusCode.OK, cancellation);

        using (var withdrawn = await administrator.PostAsJsonAsync(first.Administrative + "/withdraw", new { published.Version }, cancellation))
        {
            var unpublished = await ExpectJsonAsync<WorkspaceLayerResponse>(withdrawn, HttpStatusCode.OK, cancellation);
            Assert.Equal(WorkspaceLayerPublicationState.Draft, unpublished.State);
            Assert.NotEqual(published.Version, unpublished.Version);
        }
        await ExpectCatalogueNotFoundAsync(viewer, first, cancellation);
        using var remaining = await viewer.GetAsync(publishedPath, cancellation);
        Assert.Equal(second.Id, Assert.Single((await ExpectJsonAsync<WorkspacePublishedLayerPage>(remaining, HttpStatusCode.OK, cancellation)).Layers).Id);
        await ExpectAsync(platform, HttpMethod.Delete, second.Grant(member.Id, "discover"), HttpStatusCode.NoContent, cancellation);
        await ExpectAsync(viewer, HttpMethod.Get, second.PublicMetadata, HttpStatusCode.Forbidden, cancellation);

        using var secureCatalogue = await viewer.GetAsync(ReferenceCatalogue, cancellation);
        Assert.Equal(ReferenceLayer, Assert.Single((await ExpectJsonAsync<LayerListResponse>(secureCatalogue, HttpStatusCode.OK, cancellation)).Layers).Id);
        using var referenceProfile = application.CreateClient();
        using var catalogue = await referenceProfile.GetAsync(ReferenceCatalogue, cancellation);
        var referenceLayers = await ExpectJsonAsync<LayerListResponse>(catalogue, HttpStatusCode.OK, cancellation);
        Assert.Equal(["reference-points", "reference-lines", "reference-polygons"], referenceLayers.Layers.Select(layer => layer.Id));
    }

    [WorkspaceDatabaseFact]
    public async Task Registration_and_mutation_enforce_authority_valid_settings_and_atomic_versions()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var cancellation = limit.Token;
        await using var host = fixture.Secured();
        using var platform = fixture.CreateClient(host, PlatformToken);
        using var administrator = fixture.CreateClient(host, AdministratorToken);
        var workspace = await CreateWorkspaceAsync(platform, cancellation);
        var other = await CreateWorkspaceAsync(platform, cancellation);
        var layer = NewLayer(workspace.Id);
        var foreign = NewLayer(other.Id);
        var registrationPath = WorkspaceLayerTestResource.AdministrativeList(workspace.Id);

        using var onlyWriter = fixture.CreateClient(host, PlatformToken with { Scope = WorkspaceTestHost.PlatformWrite });
        using var onlyDelegate = fixture.CreateClient(host, PlatformToken with { Scope = PlatformDelegate });
        using var unauthorizedWrite = await onlyWriter.PostAsJsonAsync(registrationPath, Registration(layer.Id), cancellation);
        await ExpectStatusAsync(unauthorizedWrite, HttpStatusCode.Forbidden, cancellation);
        using var unauthorizedDelegation = await onlyDelegate.PostAsJsonAsync(registrationPath, Registration(layer.Id), cancellation);
        await ExpectStatusAsync(unauthorizedDelegation, HttpStatusCode.Forbidden, cancellation);

        var invalidProfile = Registration(layer.Id);
        invalidProfile["profile"]!["sourceCrs"] = "EPSG:9999";
        using var invalidCrs = await platform.PostAsJsonAsync(registrationPath, invalidProfile, cancellation);
        await ExpectStatusAsync(invalidCrs, HttpStatusCode.BadRequest, cancellation);
        invalidProfile = Registration(layer.Id);
        invalidProfile["profile"]!["bounds"]!["west"] = 181;
        using var invalidBounds = await platform.PostAsJsonAsync(registrationPath, invalidProfile, cancellation);
        await ExpectStatusAsync(invalidBounds, HttpStatusCode.BadRequest, cancellation);
        invalidProfile = Registration(layer.Id);
        invalidProfile["profile"]!["attribution"]!["source"] = "https://fixtures.example.invalid/layers?private=fixture";
        using var invalidAttribution = await platform.PostAsJsonAsync(registrationPath, invalidProfile, cancellation);
        await ExpectStatusAsync(invalidAttribution, HttpStatusCode.BadRequest, cancellation);
        invalidProfile = Registration(layer.Id);
        invalidProfile["profile"]!["delivery"] = new JsonObject { ["wms"] = true };
        using var invalidDelivery = await platform.PostAsJsonAsync(registrationPath, invalidProfile, cancellation);
        await ExpectStatusAsync(invalidDelivery, HttpStatusCode.BadRequest, cancellation);

        var registered = await RegisterAsync(platform, layer, cancellation);
        var foreignLayer = await RegisterAsync(platform, foreign, cancellation);
        using var duplicate = await platform.PostAsJsonAsync(registrationPath, Registration(layer.Id), cancellation);
        await ExpectStatusAsync(duplicate, HttpStatusCode.Conflict, cancellation);

        var delegated = await AddMemberAsync(platform, workspace.Id, NewMember(WorkspaceAdminSubject, WorkspaceMemberRole.Administrator), cancellation);
        await GrantAsync(platform, layer, delegated.Id, "discover", cancellation);
        using var grantMissing = await administrator.PutAsJsonAsync(layer.Administrative, new { registered.Version, settings = Settings("Missing edit grant") }, cancellation);
        await ExpectStatusAsync(grantMissing, HttpStatusCode.Forbidden, cancellation);
        await GrantAsync(platform, layer, delegated.Id, "edit", cancellation);

        using var wrongScope = fixture.CreateClient(host, AdministratorToken with { Scope = WorkspaceWrite + " ogf.layers.read" });
        using var operationScopeMissing = await wrongScope.PutAsJsonAsync(layer.Administrative, new { registered.Version, settings = Settings("Missing edit scope") }, cancellation);
        await ExpectStatusAsync(operationScopeMissing, HttpStatusCode.Forbidden, cancellation);
        using var readOnly = fixture.CreateClient(host, AdministratorToken with { Scope = WorkspaceTestHost.WorkspaceRead + " " + AllLayerScopes });
        using var workspaceScopeMissing = await readOnly.PutAsJsonAsync(layer.Administrative, new { registered.Version, settings = Settings("Missing workspace write") }, cancellation);
        await ExpectStatusAsync(workspaceScopeMissing, HttpStatusCode.Forbidden, cancellation);
        using var noAdmin = await platform.PutAsJsonAsync(layer.Administrative, new { registered.Version, settings = Settings("Missing live administrator") }, cancellation);
        await ExpectStatusAsync(noAdmin, HttpStatusCode.Forbidden, cancellation);
        using var crossWorkspace = await administrator.PutAsJsonAsync(foreign.Administrative, new { foreignLayer.Version, settings = Settings("Foreign change") }, cancellation);
        await ExpectStatusAsync(crossWorkspace, HttpStatusCode.Forbidden, cancellation);
        using var invalidSettings = await administrator.PutAsJsonAsync(layer.Administrative, new { registered.Version, settings = Settings("Invalid opacity", opacity: 1.5) }, cancellation);
        await ExpectStatusAsync(invalidSettings, HttpStatusCode.BadRequest, cancellation);

        var updates = await Task.WhenAll(
            administrator.PutAsJsonAsync(layer.Administrative, new { registered.Version, settings = Settings("Concurrent edit A") }, cancellation),
            administrator.PutAsJsonAsync(layer.Administrative, new { registered.Version, settings = Settings("Concurrent edit B") }, cancellation));
        using var accepted = Assert.Single(updates, response => response.StatusCode == HttpStatusCode.OK);
        using var conflict = Assert.Single(updates, response => response != accepted);
        await ExpectStatusAsync(conflict, HttpStatusCode.Conflict, cancellation);
        var winner = await ExpectJsonAsync<WorkspaceLayerResponse>(accepted, HttpStatusCode.OK, cancellation);
        Assert.Contains(winner.Settings.Title, new[] { "Concurrent edit A", "Concurrent edit B" });
        Assert.NotEqual(registered.Version, winner.Version);
        Assert.Equal(registered.Profile, winner.Profile);
        using var selected = await administrator.GetAsync(layer.Administrative, cancellation);
        Assert.Equal(winner, await ExpectJsonAsync<WorkspaceLayerResponse>(selected, HttpStatusCode.OK, cancellation));

        using var stalePublish = await administrator.PostAsJsonAsync(layer.Administrative + "/publish", new { registered.Version }, cancellation);
        await ExpectStatusAsync(stalePublish, HttpStatusCode.Conflict, cancellation);
        var published = await PublishAsync(administrator, layer, winner.Version, cancellation);
        using var invalidTransition = await administrator.PostAsJsonAsync(layer.Administrative + "/publish", new { published.Version }, cancellation);
        await ExpectStatusAsync(invalidTransition, HttpStatusCode.Conflict, cancellation);

        await using var owner = await OpenOwnerAsync(cancellation);
        var journal = await AdminAuditStore.ReadWorkspaceAsync(owner, workspace.Id.ToString("D"), new(30), cancellation);
        var changes = journal.Entries.Select(row => row.Event).Where(entry => entry.ResourceId == layer.Id).ToArray();
        Assert.Equal(["workspace.layer.published", "workspace.layer.settings.updated", "workspace.layer.registered"], changes.Select(entry => entry.ActionCode));
        Assert.Equal([WorkspaceAdminSubject, WorkspaceAdminSubject, PlatformSubject], changes.Select(entry => entry.ActorSubject));
        Assert.All(changes, entry =>
        {
            Assert.Equal(AdminAuditOutcome.Succeeded, entry.Outcome);
            Assert.Equal(TestTokenIssuer.Issuer, entry.ActorIssuer);
            Assert.Equal(workspace.Id.ToString("D"), entry.WorkspaceId);
        });
    }

    private static WorkspaceLayerTestResource NewLayer(Guid workspaceId) => new(workspaceId, $"layer-{Guid.NewGuid():N}");

    private static JsonObject Registration(string layerId) => new()
    {
        ["layerId"] = layerId,
        ["profile"] = new JsonObject
        {
            ["geometryType"] = "Point",
            ["sourceCrs"] = "EPSG:4326",
            ["bounds"] = new JsonObject { ["west"] = 23.31, ["south"] = 42.69, ["east"] = 23.33, ["north"] = 42.71 },
            ["attribution"] = new JsonObject { ["license"] = "CC0-1.0", ["source"] = "https://fixtures.example.invalid/layers" }
        },
        ["settings"] = Settings("Layer publication fixture")
    };

    private static JsonObject Settings(string title, double opacity = 0.7) => new()
    {
        ["title"] = title,
        ["description"] = "Synthetic metadata for the disposable workspace tests.",
        ["color"] = "#1070AA",
        ["opacity"] = opacity
    };

    private static async Task<WorkspaceLayerResponse> RegisterAsync(HttpClient client, WorkspaceLayerTestResource layer,
        CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync(WorkspaceLayerTestResource.AdministrativeList(layer.WorkspaceId),
            Registration(layer.Id), cancellationToken);
        var registered = await ExpectJsonAsync<WorkspaceLayerResponse>(response, HttpStatusCode.Created, cancellationToken);
        Assert.Equal(layer.Id, registered.LayerId);
        Assert.Equal(layer.WorkspaceId, registered.WorkspaceId);
        Assert.Equal(WorkspaceLayerPublicationState.Draft, registered.State);
        Assert.NotEqual(Guid.Empty, registered.Version);
        return registered;
    }

    private static Task GrantAsync(HttpClient client, WorkspaceLayerTestResource layer, Guid memberId, string operation,
        CancellationToken cancellationToken) => ExpectAsync(client, HttpMethod.Put, layer.Grant(memberId, operation), HttpStatusCode.NoContent, cancellationToken);

    private static async Task<WorkspaceLayerResponse> PublishAsync(HttpClient client, WorkspaceLayerTestResource layer,
        Guid version, CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync(layer.Administrative + "/publish", new { version }, cancellationToken);
        return await ExpectJsonAsync<WorkspaceLayerResponse>(response, HttpStatusCode.OK, cancellationToken);
    }

    private static async Task ExpectCatalogueNotFoundAsync(HttpClient client, WorkspaceLayerTestResource layer, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync(layer.PublicMetadata, cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken);
        Assert.NotNull(problem);
        Assert.Equal("urn:opengeoforge:problem:layer-not-found", problem.Type);
    }
}
