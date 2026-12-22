using GeoGateway.Api.Features.Administration.Audit;
using GeoGateway.Api.Features.Administration.Workspaces.Configuration;
using Microsoft.Extensions.Options;
using Npgsql;
using OpenGeoForge.Contracts.Administration.Workspaces.Models;
using OpenGeoForge.Contracts.Administration.Workspaces.Requests;
using OpenGeoForge.Contracts.Administration.Workspaces.Responses;

namespace GeoGateway.Api.Features.Administration.Workspaces.Data;

internal sealed class WorkspaceDirectoryStore : IAsyncDisposable
{
    private readonly NpgsqlDataSource? dataSource;

    internal bool Enabled => dataSource is not null;

    internal ValueTask<NpgsqlConnection> OpenConnectionAsync(CancellationToken cancellationToken) =>
        DataSource.OpenConnectionAsync(cancellationToken);

    public WorkspaceDirectoryStore(IOptions<WorkspaceDirectoryOptions> options)
    {
        var configuration = options.Value;
        if (!configuration.Enabled)
        {
            return;
        }

        var connection = new NpgsqlConnectionStringBuilder
        {
            Host = configuration.Host,
            Port = configuration.Port,
            Database = "opengeoforge",
            Username = "opengeoforge_workspace_directory",
            SslMode = configuration.UseTls ? SslMode.VerifyFull : SslMode.Disable,
            GssEncryptionMode = GssEncryptionMode.Disable,
            Timeout = 2,
            CommandTimeout = 3,
            CancellationTimeout = 1000,
            MaxPoolSize = 8,
            IncludeErrorDetail = false,
            LogParameters = false,
            Options = "-c statement_timeout=2500 -c lock_timeout=1500"
        };
        var builder = new NpgsqlDataSourceBuilder(connection.ConnectionString);
        builder.UsePasswordProvider(
            _ => throw new NotSupportedException("Workspace storage requires asynchronous database connections."),
            async (_, cancellationToken) => (await File.ReadAllTextAsync(configuration.PasswordFile, cancellationToken)).Trim());
        dataSource = builder.Build();
    }

    internal async Task CheckReadinessAsync(CancellationToken cancellationToken)
    {
        if (dataSource is null)
        {
            return;
        }
        await using var command = dataSource.CreateCommand("SELECT workspace_id FROM workspace_directory.workspaces LIMIT 0");
        await command.ExecuteScalarAsync(cancellationToken);
    }

    internal async Task<WorkspaceListResponse> ListAsync(WorkspacePageRequest page, CancellationToken cancellationToken)
    {
        await using var command = WorkspaceDirectorySql.List(DataSource, page);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var workspaces = new List<WorkspaceResponse>(page.Size);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (workspaces.Count == page.Size)
            {
                return new WorkspaceListResponse { Workspaces = workspaces.AsReadOnly(), NextCursor = workspaces[^1].Id };
            }
            workspaces.Add(ReadWorkspace(reader));
        }
        return new WorkspaceListResponse { Workspaces = workspaces.AsReadOnly() };
    }

    internal async Task<WorkspaceResponse?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await DataSource.OpenConnectionAsync(cancellationToken);
        await using var command = WorkspaceDirectorySql.Find(connection, id);
        return await ReadOneAsync(command, cancellationToken);
    }

    internal Task<WorkspaceMutationResult> CreateAsync(WorkspaceMetadata metadata, WorkspaceActor actor, CancellationToken cancellationToken) =>
        SaveAsync(new("workspace.created"), actor, transaction => WorkspaceDirectorySql.Create(transaction, metadata), cancellationToken);

    internal Task<WorkspaceMutationResult> UpdateAsync(Guid id, UpdateWorkspaceRequest update, WorkspaceActor actor, CancellationToken cancellationToken) =>
        SaveAsync(new("workspace.updated", id, update.Version), actor, transaction => WorkspaceDirectorySql.Edit(transaction, id, update), cancellationToken);

    internal Task<WorkspaceMutationResult> SetStateAsync(Guid id, Guid version, WorkspaceState state, WorkspaceActor actor, CancellationToken cancellationToken) =>
        SaveAsync(new(state == WorkspaceState.Paused ? "workspace.paused" : "workspace.resumed", id, version), actor,
            transaction => WorkspaceDirectorySql.ChangeState(transaction, id, version, state), cancellationToken);

    private NpgsqlDataSource DataSource => dataSource ?? throw new InvalidOperationException("The workspace directory is disabled.");

    private async Task<WorkspaceMutationResult> SaveAsync(WorkspaceMutation mutation, WorkspaceActor actor,
        Func<NpgsqlTransaction, NpgsqlCommand> createCommand, CancellationToken cancellationToken)
    {
        await using var connection = await DataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = createCommand(transaction);

        WorkspaceResponse? workspace;
        try
        {
            workspace = await ReadOneAsync(command, cancellationToken);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation &&
                                                  exception.ConstraintName == WorkspaceDirectorySql.SlugConstraint)
        {
            return new(WorkspaceMutationStatus.SlugConflict);
        }

        if (workspace is null)
        {
            if (mutation.Id is not Guid id)
            {
                return new(WorkspaceMutationStatus.SlugConflict);
            }
            await using var find = WorkspaceDirectorySql.Find(connection, id, transaction);
            var current = await ReadOneAsync(find, cancellationToken);
            return new(current is null ? WorkspaceMutationStatus.NotFound :
                current.Version != mutation.Version ? WorkspaceMutationStatus.VersionConflict : WorkspaceMutationStatus.StateConflict);
        }

        var workspaceId = workspace.Id.ToString("D");
        await AdminAuditStore.AppendAsync(transaction, new AdminAuditEvent
        {
            ActorIssuer = actor.Issuer,
            ActorSubject = actor.Subject,
            ActionCode = mutation.ActionCode,
            ResourceId = workspaceId,
            WorkspaceId = workspaceId,
            Outcome = AdminAuditOutcome.Succeeded,
            CorrelationId = actor.CorrelationId
        }, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(WorkspaceMutationStatus.Applied, workspace);
    }

    private static async Task<WorkspaceResponse?> ReadOneAsync(NpgsqlCommand command, CancellationToken cancellationToken)
    {
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadWorkspace(reader) : null;
    }

    private static WorkspaceResponse ReadWorkspace(NpgsqlDataReader reader) => new()
    {
        Id = reader.GetGuid(0),
        Metadata = new WorkspaceMetadata
        {
            Slug = reader.GetString(1),
            DisplayName = reader.GetString(2),
            Description = reader.IsDBNull(3) ? null : reader.GetString(3)
        },
        State = (WorkspaceState)reader.GetInt16(4),
        Version = reader.GetGuid(5),
        CreatedAt = reader.GetFieldValue<DateTimeOffset>(6),
        UpdatedAt = reader.GetFieldValue<DateTimeOffset>(7)
    };

    public ValueTask DisposeAsync() => dataSource?.DisposeAsync() ?? ValueTask.CompletedTask;

    private readonly record struct WorkspaceMutation(string ActionCode, Guid? Id = null, Guid? Version = null);
}
