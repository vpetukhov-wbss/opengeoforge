using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GeoGateway.Api.Features.Administration.Audit;
using GeoGateway.Api.Features.Administration.Workspaces.Data;
using GeoGateway.Api.Tests.AccessControl.Infrastructure;
using GeoGateway.Api.Tests.Administration.Audit;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OpenGeoForge.Contracts.Administration.Workspaces.Models;
using OpenGeoForge.Contracts.Administration.Workspaces.Requests;
using OpenGeoForge.Contracts.Administration.Workspaces.Responses;
using Xunit;

namespace GeoGateway.Api.Tests.Administration.Workspaces;

public sealed class WorkspaceDirectoryDatabaseTests(TestTokenIssuer issuer, WebApplicationFactory<Program> application)
    : IClassFixture<TestTokenIssuer>, IClassFixture<WebApplicationFactory<Program>>
{
    private const string DirectoryPath = WorkspaceTestHost.Path;
    private const string ActorSubject = "workspace-operator";
    private const string BothScopes = WorkspaceTestHost.PlatformRead + " " + WorkspaceTestHost.PlatformWrite;
    private readonly WorkspaceTestHost fixture = new(issuer, application);

    [WorkspaceDatabaseFact]
    public async Task Directory_lifecycle_is_durable_and_audits_only_committed_writes()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var cancellation = limit.Token;
        var metadata = NewMetadata();
        WorkspaceResponse final;
        WorkspaceResponse other;

        await using (var host = fixture.Secured(useDatabase: true))
        {
            using var client = host.CreateClient();
            fixture.Authorize(client, new TokenRequest { Scope = BothScopes, Subject = ActorSubject });
            var creates = await Task.WhenAll(client.PostAsJsonAsync(DirectoryPath, metadata, cancellation),
                client.PostAsJsonAsync(DirectoryPath, metadata, cancellation));
            using var creation = Assert.Single(creates, response => response.StatusCode == HttpStatusCode.Created);
            using var duplicate = Assert.Single(creates, response => response != creation);
            await AssertProblemAsync(duplicate, HttpStatusCode.Conflict, "workspace-slug-conflict", cancellation);
            var active = await ReadWorkspaceAsync(creation, HttpStatusCode.Created, cancellation);
            Assert.Equal(WorkspaceState.Active, active.State);
            Assert.NotEqual(Guid.Empty, active.Id);
            Assert.NotEqual(Guid.Empty, active.Version);
            Assert.Equal(metadata, active.Metadata);
            Assert.NotNull(creation.Headers.Location);
            Assert.Equal(At(active.Id), new Uri(client.BaseAddress!, creation.Headers.Location).AbsolutePath);
            using (var json = JsonDocument.Parse(await creation.Content.ReadAsStringAsync(cancellation)))
            {
                Assert.Equal("active", json.RootElement.GetProperty("state").GetString());
            }

            using var otherCreation = await client.PostAsJsonAsync(DirectoryPath, NewMetadata(), cancellation);
            other = await ReadWorkspaceAsync(otherCreation, HttpStatusCode.Created, cancellation);
            using var badPage = await client.GetAsync(DirectoryPath + "?limit=101", cancellation);
            await AssertProblemAsync(badPage, HttpStatusCode.BadRequest, "invalid-workspace-request", cancellation);
            using var badCreate = await client.PostAsJsonAsync(DirectoryPath, metadata with { Slug = "Two--Words", DisplayName = "  " }, cancellation);
            await AssertProblemAsync(badCreate, HttpStatusCode.BadRequest, "invalid-workspace-request", cancellation);
            using var noVersion = await client.PostAsJsonAsync(At(active.Id) + "/pause", new SetWorkspaceStateRequest { Version = Guid.Empty }, cancellation);
            await AssertProblemAsync(noVersion, HttpStatusCode.BadRequest, "invalid-workspace-request", cancellation);
            using var conflictingEdit = await client.PutAsJsonAsync(At(active.Id),
                new UpdateWorkspaceRequest { Metadata = other.Metadata, Version = active.Version }, cancellation);
            await AssertProblemAsync(conflictingEdit, HttpStatusCode.Conflict, "workspace-slug-conflict", cancellation);

            var renamed = metadata with { Slug = metadata.Slug + "-renamed", DisplayName = "Renamed workspace" };
            var edit = new UpdateWorkspaceRequest { Metadata = renamed, Version = active.Version };
            var edits = await Task.WhenAll(client.PutAsJsonAsync(At(active.Id), edit, cancellation),
                client.PutAsJsonAsync(At(active.Id), edit, cancellation));
            using var saved = Assert.Single(edits, response => response.StatusCode == HttpStatusCode.OK);
            using var stale = Assert.Single(edits, response => response != saved);
            await AssertProblemAsync(stale, HttpStatusCode.Conflict, "workspace-version-conflict", cancellation);
            var updated = await ReadWorkspaceAsync(saved, HttpStatusCode.OK, cancellation);
            Assert.Equal(active.Id, updated.Id);
            Assert.Equal(active.CreatedAt, updated.CreatedAt);
            Assert.Equal(renamed, updated.Metadata);
            Assert.NotEqual(active.Version, updated.Version);

            using var stalePause = await client.PostAsJsonAsync(At(active.Id) + "/pause", new SetWorkspaceStateRequest { Version = active.Version }, cancellation);
            await AssertProblemAsync(stalePause, HttpStatusCode.Conflict, "workspace-version-conflict", cancellation);
            using var pause = await client.PostAsJsonAsync(At(active.Id) + "/pause", new SetWorkspaceStateRequest { Version = updated.Version }, cancellation);
            var paused = await ReadWorkspaceAsync(pause, HttpStatusCode.OK, cancellation);
            Assert.Equal(WorkspaceState.Paused, paused.State);
            Assert.NotEqual(updated.Version, paused.Version);
            var pausedVersion = new SetWorkspaceStateRequest { Version = paused.Version };
            using var repeatedPause = await client.PostAsJsonAsync(At(active.Id) + "/pause", pausedVersion, cancellation);
            await AssertProblemAsync(repeatedPause, HttpStatusCode.Conflict, "workspace-state-conflict", cancellation);
            using var resume = await client.PostAsJsonAsync(At(active.Id) + "/resume", pausedVersion, cancellation);
            final = await ReadWorkspaceAsync(resume, HttpStatusCode.OK, cancellation);
            Assert.Equal(WorkspaceState.Active, final.State);
            Assert.Equal(active.Id, final.Id);
            Assert.Equal(renamed, final.Metadata);
            Assert.NotEqual(paused.Version, final.Version);
            Assert.True(final.UpdatedAt >= paused.UpdatedAt);
        }

        await using var restarted = fixture.Secured(useDatabase: true);
        using var reader = restarted.CreateClient();
        fixture.Authorize(reader, new TokenRequest { Scope = WorkspaceTestHost.PlatformRead });
        using var detail = await reader.GetAsync(At(final.Id), cancellation);
        Assert.Equal(final, await ReadWorkspaceAsync(detail, HttpStatusCode.OK, cancellation));
        using var otherDetail = await reader.GetAsync(At(other.Id), cancellation);
        Assert.Equal(other, await ReadWorkspaceAsync(otherDetail, HttpStatusCode.OK, cancellation));
        using var missing = await reader.GetAsync(At(Guid.NewGuid()), cancellation);
        await AssertProblemAsync(missing, HttpStatusCode.NotFound, "workspace-not-found", cancellation);

        var firstPage = await reader.GetFromJsonAsync<WorkspaceListResponse>(DirectoryPath + "?limit=1", cancellation);
        Assert.NotNull(firstPage);
        var first = Assert.Single(firstPage.Workspaces);
        Assert.Equal(first.Id, firstPage.NextCursor);
        var nextPage = await reader.GetFromJsonAsync<WorkspaceListResponse>(DirectoryPath + $"?limit=1&after={firstPage.NextCursor}", cancellation);
        Assert.NotNull(nextPage);
        Assert.NotEqual(first.Id, Assert.Single(nextPage.Workspaces).Id);
        using var scoped = restarted.CreateClient();
        fixture.Authorize(scoped, new TokenRequest
        {
            Scope = WorkspaceTestHost.WorkspaceRead,
            ExtraClaims = new() { ["ogf_workspace_admin"] = new[] { other.Id.ToString("D") } }
        });
        using var otherWorkspaceDenied = await scoped.GetAsync(At(final.Id), cancellation);
        await AssertProblemAsync(otherWorkspaceDenied, HttpStatusCode.Forbidden, "access-denied", cancellation);

        await using var audit = await OpenAsync("opengeoforge_bootstrap", AuditDatabaseFactAttribute.PasswordFileVariable, cancellation);
        var id = final.Id.ToString("D");
        var journal = await AdminAuditStore.ReadWorkspaceAsync(audit, id, new(10), cancellation);
        Assert.Equal(["workspace.resumed", "workspace.paused", "workspace.updated", "workspace.created"],
            journal.Entries.Select(row => row.Event.ActionCode));
        Assert.All(journal.Entries, row =>
        {
            Assert.Equal(id, row.Event.ResourceId);
            Assert.Equal(id, row.Event.WorkspaceId);
            Assert.Equal(TestTokenIssuer.Issuer, row.Event.ActorIssuer);
            Assert.Equal(ActorSubject, row.Event.ActorSubject);
            Assert.Equal(AdminAuditOutcome.Succeeded, row.Event.Outcome);
            Assert.False(string.IsNullOrWhiteSpace(row.Event.CorrelationId));
        });
        var otherJournal = await AdminAuditStore.ReadWorkspaceAsync(audit, other.Id.ToString("D"), new(10), cancellation);
        Assert.Equal("workspace.created", Assert.Single(otherJournal.Entries).Event.ActionCode);
    }

    [WorkspaceDatabaseFact]
    public async Task Audit_failure_rolls_back_creation_and_runtime_credentials_cannot_change_storage_ownership()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var cancellation = limit.Token;
        var metadata = NewMetadata();
        await using var host = fixture.Secured(useDatabase: true);
        var store = host.Services.GetRequiredService<WorkspaceDirectoryStore>();
        var missingActor = new WorkspaceActor(TestTokenIssuer.Issuer, "", "test-correlation");
        await Assert.ThrowsAsync<ArgumentException>(() => store.CreateAsync(metadata, missingActor, cancellation));

        await using var directory = await OpenAsync("opengeoforge_workspace_directory", WorkspaceTestHost.DirectoryPasswordVariable, cancellation);
        await using var lookup = new NpgsqlCommand("SELECT EXISTS (SELECT FROM workspace_directory.workspaces WHERE slug = @slug)", directory);
        lookup.Parameters.AddWithValue("slug", metadata.Slug);
        Assert.Equal(false, await lookup.ExecuteScalarAsync(cancellation));

        foreach (var statement in new[]
        {
            "UPDATE workspace_directory.workspaces SET workspace_id = gen_random_uuid()",
            "UPDATE workspace_directory.workspaces SET version = gen_random_uuid()",
            "DELETE FROM workspace_directory.workspaces",
            "SELECT event_id FROM administrative_audit.events",
            "SELECT id FROM features.reference_points"
        })
        {
            await using var command = new NpgsqlCommand(statement, directory);
            var denied = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(cancellation));
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, denied.SqlState);
        }
    }

    private static WorkspaceMetadata NewMetadata() => new()
    {
        Slug = $"workspace-{Guid.NewGuid():N}",
        DisplayName = "Test workspace",
        Description = "Synthetic administrative fixture"
    };

    private static string At(Guid id) => $"{DirectoryPath}/{id:D}";

    private static async Task<WorkspaceResponse> ReadWorkspaceAsync(HttpResponseMessage response, HttpStatusCode status, CancellationToken cancellationToken)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var workspace = await response.Content.ReadFromJsonAsync<WorkspaceResponse>(cancellationToken);
        return Assert.IsType<WorkspaceResponse>(workspace);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code, CancellationToken cancellationToken)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken);
        Assert.NotNull(problem);
        Assert.Equal("urn:opengeoforge:problem:" + code, problem.Type);
    }

    private static async Task<NpgsqlConnection> OpenAsync(string username, string passwordVariable, CancellationToken cancellationToken)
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
}
