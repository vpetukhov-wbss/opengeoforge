using System.Net;
using System.Net.Http.Json;
using GeoGateway.Api.Features.Administration.Audit;
using GeoGateway.Api.Tests.AccessControl.Infrastructure;
using GeoGateway.Api.Tests.Administration.Workspaces;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Npgsql;
using OpenGeoForge.Contracts.Administration.Membership.Models;
using OpenGeoForge.Contracts.Administration.Membership.Responses;
using OpenGeoForge.Contracts.Administration.Responses;
using OpenGeoForge.Contracts.Catalog.Models;
using Xunit;
using static GeoGateway.Api.Tests.Administration.Membership.WorkspaceMembershipTestFixture;

namespace GeoGateway.Api.Tests.Administration.Membership;

public sealed class WorkspaceMembershipDatabaseTests(TestTokenIssuer issuer, WebApplicationFactory<Program> application)
    : IClassFixture<TestTokenIssuer>, IClassFixture<WebApplicationFactory<Program>>
{
    private const string ContextPath = "/api/v1/admin/context";
    private readonly WorkspaceMembershipTestFixture fixture = new(issuer, application);

    [WorkspaceDatabaseFact]
    public async Task Delegation_requires_platform_authority_and_live_membership_bound_to_the_verified_issuer_and_subject()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var cancellation = limit.Token;
        await using var host = fixture.Secured();
        using var platform = fixture.CreateClient(host, PlatformToken);
        var workspace = await CreateWorkspaceAsync(platform, cancellation);
        var other = await CreateWorkspaceAsync(platform, cancellation);
        var otherMember = await AddMemberAsync(platform, other.Id, NewMember("membership-unrelated"), cancellation);
        var administratorSubject = $"membership-delegation-admin-{Guid.NewGuid():N}";
        var administrator = NewMember(administratorSubject, WorkspaceMemberRole.Administrator);

        using var scoped = fixture.CreateClient(host, AdministratorToken with
        {
            Subject = administratorSubject,
            ExtraClaims = new() { ["ogf_workspace_admin"] = new[] { workspace.Id.ToString("D"), other.Id.ToString("D") } }
        });
        using var directoryWriter = fixture.CreateClient(host, PlatformToken with { Scope = WorkspaceTestHost.PlatformWrite });
        using var wrongTenant = fixture.CreateClient(host, PlatformToken with { Tenant = "tenant-b" });
        using var anonymous = host.CreateClient();
        await ExpectAsync(anonymous, HttpMethod.Get, Members(workspace.Id), HttpStatusCode.Unauthorized, cancellation);
        await ExpectAsync(wrongTenant, HttpMethod.Get, Members(workspace.Id), HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(scoped, HttpMethod.Get, ContextPath, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(scoped, HttpMethod.Get, Members(workspace.Id), HttpStatusCode.Forbidden, cancellation);
        using var missingScope = await directoryWriter.PostAsJsonAsync(Members(workspace.Id), administrator, cancellation);
        await ExpectStatusAsync(missingScope, HttpStatusCode.Forbidden, cancellation);

        var wrongIssuer = await AddMemberAsync(platform, workspace.Id, administrator with
        {
            Issuer = "https://second-identity.example.invalid"
        }, cancellation);
        await ExpectAsync(scoped, HttpMethod.Get, ContextPath, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(scoped, HttpMethod.Get, Members(workspace.Id), HttpStatusCode.Forbidden, cancellation);

        var granted = await AddMemberAsync(platform, workspace.Id, administrator, cancellation);
        using var context = await scoped.GetAsync(ContextPath, cancellation);
        var access = await ExpectJsonAsync<AdminContextResponse>(context, HttpStatusCode.OK, cancellation);
        Assert.Equal([workspace.Id.ToString("D")], access.WorkspaceIds);
        Assert.Equal(workspace.Metadata.DisplayName, Assert.Single(access.WorkspaceNames).Value);
        Assert.True(access.CanWriteWorkspace);
        Assert.Null(access.PlatformGrantScopes);
        using var readOnly = fixture.CreateClient(host, AdministratorToken with
        {
            Subject = administratorSubject,
            Scope = WorkspaceTestHost.WorkspaceRead
        });
        var reader = await readOnly.GetFromJsonAsync<AdminContextResponse>(ContextPath, cancellation);
        Assert.NotNull(reader);
        Assert.False(reader.CanWriteWorkspace);
        Assert.Equal(workspace.Metadata.DisplayName, reader.WorkspaceNames[workspace.Id.ToString("D")]);
        Assert.False(access.CanReadPlatform);
        Assert.False(access.CanWritePlatform);

        var ordinary = await AddMemberAsync(scoped, workspace.Id, NewMember(MemberSubject), cancellation);
        Assert.Equal(granted, await AddMemberAsync(platform, workspace.Id, administrator, cancellation));
        using var differentRole = await platform.PostAsJsonAsync(Members(workspace.Id), administrator with { Role = WorkspaceMemberRole.Member }, cancellation);
        await ExpectStatusAsync(differentRole, HttpStatusCode.Conflict, cancellation);
        using var cannotDelegateAdmin = await scoped.PostAsJsonAsync(Members(workspace.Id),
            NewMember("membership-second-admin", WorkspaceMemberRole.Administrator), cancellation);
        await ExpectStatusAsync(cannotDelegateAdmin, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(scoped, HttpMethod.Delete, Member(workspace.Id, granted.Id), HttpStatusCode.NotFound, cancellation);
        await ExpectAsync(scoped, HttpMethod.Get, Members(other.Id), HttpStatusCode.Forbidden, cancellation);
        using var crossWorkspace = await scoped.PostAsJsonAsync(Members(other.Id), NewMember(MemberSubject), cancellation);
        await ExpectStatusAsync(crossWorkspace, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(scoped, HttpMethod.Delete, Member(workspace.Id, otherMember.Id), HttpStatusCode.NotFound, cancellation);

        using var first = await scoped.GetAsync(Members(workspace.Id) + "?limit=1", cancellation);
        var firstPage = await ExpectJsonAsync<WorkspaceMemberPage>(first, HttpStatusCode.OK, cancellation);
        Assert.Equal(Assert.Single(firstPage.Members).Id, firstPage.NextCursor);
        using var rest = await scoped.GetAsync(Members(workspace.Id) + $"?limit=2&after={firstPage.NextCursor:D}", cancellation);
        var secondPage = await ExpectJsonAsync<WorkspaceMemberPage>(rest, HttpStatusCode.OK, cancellation);
        Assert.Null(secondPage.NextCursor);
        Assert.Equal(new[] { wrongIssuer.Id, granted.Id, ordinary.Id }.Order(),
            firstPage.Members.Concat(secondPage.Members).Select(member => member.Id).Order());

        await ExpectAsync(platform, HttpMethod.Delete, Member(workspace.Id, granted.Id), HttpStatusCode.NoContent, cancellation);
        await ExpectAsync(scoped, HttpMethod.Get, ContextPath, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(scoped, HttpMethod.Get, Members(workspace.Id), HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(scoped, HttpMethod.Delete, Member(workspace.Id, ordinary.Id), HttpStatusCode.Forbidden, cancellation);

        await using var journal = await OpenOwnerAsync(cancellation);
        var page = await AdminAuditStore.ReadWorkspaceAsync(journal, workspace.Id.ToString("D"), new(20), cancellation);
        var memberEvents = page.Entries.Select(row => row.Event).Where(entry => entry.ActionCode.StartsWith("workspace.member.", StringComparison.Ordinal)).ToArray();
        Assert.Equal(4, memberEvents.Length);
        Assert.Equal(3, memberEvents.Count(entry => entry.ActionCode == "workspace.member.added"));
        var revoked = Assert.Single(memberEvents, entry => entry.ActionCode == "workspace.member.revoked");
        Assert.Equal(granted.Id.ToString("D"), revoked.ResourceId);
        Assert.Equal(PlatformSubject, revoked.ActorSubject);
        Assert.Contains(memberEvents, entry => entry.ActorSubject == administratorSubject && entry.ResourceId == ordinary.Id.ToString("D"));
        Assert.All(memberEvents, entry =>
        {
            Assert.Equal(TestTokenIssuer.Issuer, entry.ActorIssuer);
            Assert.Equal(AdminAuditOutcome.Succeeded, entry.Outcome);
        });
    }

    [WorkspaceDatabaseFact]
    public async Task Exact_layer_grants_gate_each_operation_and_revocation_applies_to_the_same_token()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var cancellation = limit.Token;
        await using var host = fixture.Secured();
        using var platform = fixture.CreateClient(host, PlatformToken);
        using var scoped = fixture.CreateClient(host, AdministratorToken);
        var workspace = await CreateWorkspaceAsync(platform, cancellation);
        var other = await CreateWorkspaceAsync(platform, cancellation);
        await using var owner = await OpenOwnerAsync(cancellation);
        var layer = await SeedLayerAsync(owner, workspace.Id, cancellation);
        var otherLayer = await SeedLayerAsync(owner, other.Id, cancellation);

        var administrator = await AddMemberAsync(platform, workspace.Id,
            NewMember(WorkspaceAdminSubject, WorkspaceMemberRole.Administrator), cancellation);
        var memberRequest = NewMember(MemberSubject);
        var member = await AddMemberAsync(scoped, workspace.Id, memberRequest, cancellation);
        var token = new TokenRequest { Subject = MemberSubject, Scope = AllLayerScopes, Layers = [layer.Id, otherLayer.Id] };
        using var actor = fixture.CreateClient(host, token);
        await using var probes = await fixture.StartLayerProbesAsync(cancellation);
        using var data = probes.GetTestClient();
        data.DefaultRequestHeaders.Authorization = actor.DefaultRequestHeaders.Authorization;
        await ExpectAsync(platform, HttpMethod.Get, layer.Permissions, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(scoped, HttpMethod.Get, layer.Permissions, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(actor, HttpMethod.Get, layer.Permissions, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(data, HttpMethod.Get, layer.RenderProbe, HttpStatusCode.Forbidden, cancellation);

        using var limitedDelegate = fixture.CreateClient(host, PlatformToken with { Scope = PlatformDelegate + " ogf.layers.read" });
        await ExpectAsync(limitedDelegate, HttpMethod.Put, layer.Grant(administrator.Id, "query"), HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(platform, HttpMethod.Put, layer.Grant(administrator.Id, "discover"), HttpStatusCode.NoContent, cancellation);
        await ExpectAsync(platform, HttpMethod.Put, layer.Grant(administrator.Id, "query"), HttpStatusCode.NoContent, cancellation);
        await ExpectAsync(scoped, HttpMethod.Put, layer.Grant(member.Id, "discover"), HttpStatusCode.NoContent, cancellation);
        var queryGrant = layer.Grant(member.Id, "query");
        await Task.WhenAll(ExpectAsync(scoped, HttpMethod.Put, queryGrant, HttpStatusCode.NoContent, cancellation),
            ExpectAsync(scoped, HttpMethod.Put, queryGrant, HttpStatusCode.NoContent, cancellation));
        await ExpectAsync(scoped, HttpMethod.Put, layer.Grant(member.Id, "edit"), HttpStatusCode.Forbidden, cancellation);

        var crossed = new MembershipTestLayer(other.Id, layer.Id);
        await ExpectAsync(platform, HttpMethod.Put, crossed.Grant(member.Id, "discover"), HttpStatusCode.NotFound, cancellation);
        await ExpectAsync(actor, HttpMethod.Get, otherLayer.Permissions, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(data, HttpMethod.Get, otherLayer.QueryProbe, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(data, HttpMethod.Get, layer.QueryProbe, HttpStatusCode.NoContent, cancellation);
        await ExpectAsync(data, HttpMethod.Get, layer.RenderProbe, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(data, HttpMethod.Put, layer.QueryProbe, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(platform, HttpMethod.Put, layer.Grant(member.Id, "render"), HttpStatusCode.NoContent, cancellation);
        await ExpectAsync(platform, HttpMethod.Put, layer.Grant(member.Id, "edit"), HttpStatusCode.NoContent, cancellation);
        await ExpectAsync(data, HttpMethod.Get, layer.RenderProbe, HttpStatusCode.NoContent, cancellation);
        await ExpectAsync(data, HttpMethod.Put, layer.QueryProbe, HttpStatusCode.NoContent, cancellation);

        var effective = await ReadPermissionsAsync(actor, layer, cancellation);
        Assert.Equal(new LayerPermissions { Discover = true, Query = true, Render = true, Edit = true }, effective);
        using var discoverOnly = fixture.CreateClient(host, token with { Scope = "ogf.layers.read" });
        var restricted = await ReadPermissionsAsync(discoverOnly, layer, cancellation);
        Assert.Equal(new LayerPermissions { Discover = true, Query = false, Render = false, Edit = false }, restricted);

        using var grants = await scoped.GetAsync(layer.Grants, cancellation);
        var grantPage = await ExpectJsonAsync<WorkspaceLayerGrantPage>(grants, HttpStatusCode.OK, cancellation);
        Assert.Equal(new[] { administrator.Id, member.Id }.Order(), grantPage.Grants.Select(grant => grant.MemberId).Order());

        await ExpectAsync(scoped, HttpMethod.Delete, layer.Grant(member.Id, "query"), HttpStatusCode.NoContent, cancellation);
        await ExpectAsync(scoped, HttpMethod.Delete, layer.Grant(member.Id, "query"), HttpStatusCode.NoContent, cancellation);
        await ExpectAsync(scoped, HttpMethod.Delete, layer.Grant(member.Id, "edit"), HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(data, HttpMethod.Get, layer.QueryProbe, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(data, HttpMethod.Get, layer.RenderProbe, HttpStatusCode.NoContent, cancellation);
        Assert.False((await ReadPermissionsAsync(actor, layer, cancellation)).Query);

        var paused = await SetPausedAsync(platform, workspace, paused: true, cancellation);
        await ExpectAsync(actor, HttpMethod.Get, layer.Permissions, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(data, HttpMethod.Get, layer.RenderProbe, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(platform, HttpMethod.Put, layer.Grant(member.Id, "query"), HttpStatusCode.Conflict, cancellation);
        await SetPausedAsync(platform, paused, paused: false, cancellation);
        await ExpectAsync(data, HttpMethod.Get, layer.RenderProbe, HttpStatusCode.NoContent, cancellation);
        await ExpectAsync(data, HttpMethod.Get, layer.QueryProbe, HttpStatusCode.Forbidden, cancellation);

        await ExpectAsync(scoped, HttpMethod.Delete, Member(workspace.Id, member.Id), HttpStatusCode.NoContent, cancellation);
        await ExpectAsync(actor, HttpMethod.Get, layer.Permissions, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(data, HttpMethod.Put, layer.QueryProbe, HttpStatusCode.Forbidden, cancellation);
        var replacement = await AddMemberAsync(scoped, workspace.Id, memberRequest, cancellation);
        Assert.NotEqual(member.Id, replacement.Id);
        await ExpectAsync(actor, HttpMethod.Get, layer.Permissions, HttpStatusCode.Forbidden, cancellation);
        await ExpectAsync(platform, HttpMethod.Get, layer.Permissions, HttpStatusCode.Forbidden, cancellation);
        using var remaining = await scoped.GetAsync(layer.Grants, cancellation);
        var remainingPage = await ExpectJsonAsync<WorkspaceLayerGrantPage>(remaining, HttpStatusCode.OK, cancellation);
        Assert.Equal(administrator.Id, Assert.Single(remainingPage.Grants).MemberId);

        await VerifyJournalAndOwnershipAsync(owner, layer, cancellation);
    }

    private static async Task<LayerPermissions> ReadPermissionsAsync(HttpClient client, MembershipTestLayer layer, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync(layer.Permissions, cancellationToken);
        var result = await ExpectJsonAsync<EffectiveWorkspaceLayerPermissions>(response, HttpStatusCode.OK, cancellationToken);
        Assert.Equal(layer.WorkspaceId, result.WorkspaceId);
        return result.Permissions;
    }

    private static async Task VerifyJournalAndOwnershipAsync(NpgsqlConnection owner, MembershipTestLayer layer, CancellationToken cancellationToken)
    {
        var journal = await AdminAuditStore.ReadWorkspaceAsync(owner, layer.WorkspaceId.ToString("D"), new(50), cancellationToken);
        var events = journal.Entries.Select(row => row.Event).ToArray();
        Assert.Equal(6, events.Count(entry => entry.ActionCode.EndsWith(".granted", StringComparison.Ordinal)));
        Assert.Equal(2, events.Count(entry => entry.ActionCode == "workspace.layer.query.granted"));
        var queryRevoked = Assert.Single(events, entry => entry.ActionCode == "workspace.layer.query.revoked");
        Assert.Equal(WorkspaceAdminSubject, queryRevoked.ActorSubject);
        var editGranted = Assert.Single(events, entry => entry.ActionCode == "workspace.layer.edit.granted");
        Assert.Equal(PlatformSubject, editGranted.ActorSubject);
        Assert.DoesNotContain(events, entry => entry.ActionCode == "workspace.layer.edit.revoked");
        Assert.All(events, entry => Assert.Equal(AdminAuditOutcome.Succeeded, entry.Outcome));

        await using var directory = await OpenAsync("opengeoforge_workspace_directory", WorkspaceTestHost.DirectoryPasswordVariable, cancellationToken);
        await using var update = new NpgsqlCommand("UPDATE workspace_directory.workspace_layers SET workspace_id = @workspace WHERE layer_id = @layer", directory);
        update.Parameters.AddWithValue("workspace", layer.WorkspaceId);
        update.Parameters.AddWithValue("layer", layer.Id);
        var error = await Assert.ThrowsAsync<PostgresException>(() => update.ExecuteNonQueryAsync(cancellationToken));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
    }
}
