using System.Data;
using GeoGateway.Api.Features.AccessControl.Authorization;
using GeoGateway.Api.Features.Administration.Audit;
using GeoGateway.Api.Features.Administration.Membership.Data;
using GeoGateway.Api.Features.Administration.Workspaces.Data;
using Npgsql;
using NpgsqlTypes;
using OpenGeoForge.Contracts.Administration.Layers.Models;
using OpenGeoForge.Contracts.Administration.Layers.Requests;
using OpenGeoForge.Contracts.Administration.Layers.Responses;
using OpenGeoForge.Contracts.Administration.Workspaces.Models;
using OpenGeoForge.Contracts.Catalog.Models;

namespace GeoGateway.Api.Features.Administration.Layers.Data;

internal sealed class WorkspaceLayerStore(WorkspaceDirectoryStore directory)
{
    internal bool Enabled => directory.Enabled;

    internal async Task<WorkspaceLayerListResponse?> ListAsync(Guid workspaceId, WorkspaceLayerPageRequest page,
        WorkspaceMembershipActor actor, CancellationToken cancellationToken)
    {
        var result = await ListPageAsync(workspaceId, page, actor, administration: true, cancellationToken);
        return result is null ? null : new WorkspaceLayerListResponse
        {
            Layers = result.Layers,
            NextCursor = result.NextCursor
        };
    }

    internal Task<WorkspaceLayerResponse?> GetAsync(Guid workspaceId, string layerId, WorkspaceMembershipActor actor,
        CancellationToken cancellationToken) =>
        FindAsync(layerId, workspaceId, actor, administration: true, cancellationToken);

    internal async Task<WorkspacePublishedLayerPage?> ListPublishedAsync(Guid workspaceId, WorkspaceLayerPageRequest page,
        WorkspaceMembershipActor actor, CancellationToken cancellationToken)
    {
        var result = await ListPageAsync(workspaceId, page, actor, administration: false, cancellationToken);
        return result is null ? null : new WorkspacePublishedLayerPage
        {
            Layers = result.Layers.Select(ToLayerMetadata).ToArray(),
            NextCursor = result.NextCursor
        };
    }

    internal async Task<LayerMetadata?> GetPublishedAsync(string layerId, WorkspaceMembershipActor actor,
        CancellationToken cancellationToken)
    {
        var result = await FindAsync(layerId, null, actor, administration: false, cancellationToken);
        return result is null ? null : ToLayerMetadata(result);
    }

    internal Task<WorkspaceLayerMutation> RegisterAsync(Guid workspaceId, RegisterWorkspaceLayerRequest request,
        WorkspaceMembershipActor actor, CancellationToken cancellationToken)
    {
        var target = new WorkspaceLayerTarget(workspaceId, request.LayerId);
        return WriteAsync(target, actor, registration: true,
            transaction => RegisterLayerAsync(transaction, target, request, actor, cancellationToken), cancellationToken);
    }

    internal Task<WorkspaceLayerMutation> UpdateAsync(Guid workspaceId, string layerId, UpdateWorkspaceLayerRequest request,
        WorkspaceMembershipActor actor, CancellationToken cancellationToken)
    {
        var target = new WorkspaceLayerTarget(workspaceId, layerId);
        return WriteAsync(target, actor, registration: false, async transaction =>
        {
            await using var command = Command(transaction, WorkspaceLayerSql.UpdateSettings, target);
            command.Parameters.AddWithValue("version", NpgsqlDbType.Uuid, request.Version);
            AddSettings(command, request.Settings);
            return await FinishChangeAsync(command, transaction, target,
                new(request.Version, "workspace.layer.settings.updated"), actor, cancellationToken);
        }, cancellationToken);
    }

    internal Task<WorkspaceLayerMutation> SetPublicationAsync(WorkspaceLayerTarget target, Guid version,
        WorkspaceLayerPublicationState state, WorkspaceMembershipActor actor, CancellationToken cancellationToken) =>
        WriteAsync(target, actor, registration: false, async transaction =>
        {
            await using var command = Command(transaction, WorkspaceLayerSql.ChangePublication, target);
            command.Parameters.AddWithValue("version", NpgsqlDbType.Uuid, version);
            command.Parameters.AddWithValue("state", NpgsqlDbType.Smallint, (short)state);
            var action = state == WorkspaceLayerPublicationState.Published ? "workspace.layer.published" : "workspace.layer.withdrawn";
            return await FinishChangeAsync(command, transaction, target, new(version, action), actor, cancellationToken);
        }, cancellationToken);

    private async Task<LayerPage?> ListPageAsync(Guid workspaceId, WorkspaceLayerPageRequest page, WorkspaceMembershipActor actor,
        bool administration, CancellationToken cancellationToken)
    {
        if (!Enabled || !CanDiscover(actor, administration))
        {
            return null;
        }

        await using var connection = await directory.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(WorkspaceLayerSql.List, connection);
        command.Parameters.AddWithValue("workspace_id", NpgsqlDbType.Uuid, workspaceId);
        command.Parameters.AddWithValue("after", NpgsqlDbType.Text, page.After ?? string.Empty);
        command.Parameters.AddWithValue("limit", NpgsqlDbType.Integer, page.Size + 1);
        command.Parameters.AddWithValue("administration", NpgsqlDbType.Boolean, administration);
        AddActorIdentity(command, actor);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var layers = new List<WorkspaceLayerResponse>(page.Size);
        do
        {
            if (reader.IsDBNull(0))
            {
                break;
            }
            if (layers.Count == page.Size)
            {
                return new LayerPage(layers.AsReadOnly(), layers[^1].LayerId);
            }
            layers.Add(ReadLayer(reader));
        }
        while (await reader.ReadAsync(cancellationToken));

        return new LayerPage(layers.AsReadOnly(), null);
    }

    private async Task<WorkspaceLayerResponse?> FindAsync(string layerId, Guid? workspaceId, WorkspaceMembershipActor actor,
        bool administration, CancellationToken cancellationToken)
    {
        if (!Enabled || !CanDiscover(actor, administration))
        {
            return null;
        }

        await using var connection = await directory.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(WorkspaceLayerSql.Get, connection);
        command.Parameters.AddWithValue("workspace_id", NpgsqlDbType.Uuid, (object?)workspaceId ?? DBNull.Value);
        command.Parameters.AddWithValue("layer_id", NpgsqlDbType.Text, layerId);
        command.Parameters.AddWithValue("administration", NpgsqlDbType.Boolean, administration);
        AddActorIdentity(command, actor);
        return await ReadOneAsync(command, cancellationToken);
    }

    private async Task<WorkspaceLayerMutation> WriteAsync(WorkspaceLayerTarget target, WorkspaceMembershipActor actor,
        bool registration, Func<NpgsqlTransaction, Task<WorkspaceLayerMutation>> write, CancellationToken cancellationToken)
    {
        var hasScope = registration
            ? actor.CanWritePlatform && actor.CanDelegatePlatform
            : actor.CanWriteWorkspace && Includes(actor.OperationMask, LayerOperation.Edit);
        if (!hasScope)
        {
            return new(WorkspaceLayerMutationStatus.Denied);
        }

        await using var connection = await directory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await using var workspace = new NpgsqlCommand(WorkspaceLayerSql.LockWorkspace, connection, transaction);
        workspace.Parameters.AddWithValue("workspace_id", NpgsqlDbType.Uuid, target.WorkspaceId);
        workspace.Parameters.AddWithValue("registration", NpgsqlDbType.Boolean, registration);
        AddActorIdentity(workspace, actor);
        if (await workspace.ExecuteScalarAsync(cancellationToken) is not short state)
        {
            return new(registration ? WorkspaceLayerMutationStatus.Missing : WorkspaceLayerMutationStatus.Denied);
        }

        // Membership or the layer grant can be revoked while a request waits for the workspace lock.
        // Query live authority again in a separate READ COMMITTED statement under that lock.
        if (!registration)
        {
            await using var edit = Command(transaction, WorkspaceLayerSql.CanEdit, target);
            AddActorIdentity(edit, actor);
            if (await edit.ExecuteScalarAsync(cancellationToken) is not true)
            {
                return new(WorkspaceLayerMutationStatus.Denied);
            }
        }
        if (state != (short)WorkspaceState.Active)
        {
            return new(WorkspaceLayerMutationStatus.Paused);
        }

        var result = await write(transaction);
        if (result.Status == WorkspaceLayerMutationStatus.Applied)
        {
            await transaction.CommitAsync(cancellationToken);
        }
        return result;
    }

    private static async Task<WorkspaceLayerMutation> RegisterLayerAsync(NpgsqlTransaction transaction, WorkspaceLayerTarget target,
        RegisterWorkspaceLayerRequest request, WorkspaceMembershipActor actor, CancellationToken cancellationToken)
    {
        await using var ownership = Command(transaction, WorkspaceLayerSql.RegisterOwnership, target);
        await ownership.ExecuteNonQueryAsync(cancellationToken);
        await using var catalog = Command(transaction, WorkspaceLayerSql.RegisterCatalog, target);
        AddProfile(catalog, request.Profile);
        AddSettings(catalog, request.Settings);
        var layer = await ReadOneAsync(catalog, cancellationToken);
        if (layer is null)
        {
            return new(WorkspaceLayerMutationStatus.Duplicate);
        }
        await AppendAsync(transaction, target, "workspace.layer.registered", actor, cancellationToken);
        return new(WorkspaceLayerMutationStatus.Applied, layer);
    }

    private static async Task<WorkspaceLayerMutation> FinishChangeAsync(NpgsqlCommand command, NpgsqlTransaction transaction,
        WorkspaceLayerTarget target, LayerChange change, WorkspaceMembershipActor actor, CancellationToken cancellationToken)
    {
        var layer = await ReadOneAsync(command, cancellationToken);
        if (layer is not null)
        {
            await AppendAsync(transaction, target, change.Action, actor, cancellationToken);
            return new(WorkspaceLayerMutationStatus.Applied, layer);
        }

        await using var find = Command(transaction, WorkspaceLayerSql.GetVersion, target);
        if (await find.ExecuteScalarAsync(cancellationToken) is not Guid currentVersion)
        {
            return new(WorkspaceLayerMutationStatus.Missing);
        }
        return new(currentVersion == change.Version ? WorkspaceLayerMutationStatus.StateConflict : WorkspaceLayerMutationStatus.VersionConflict);
    }

    private static NpgsqlCommand Command(NpgsqlTransaction transaction, string sql, WorkspaceLayerTarget target)
    {
        var command = new NpgsqlCommand(sql, transaction.Connection, transaction);
        command.Parameters.AddWithValue("workspace_id", NpgsqlDbType.Uuid, target.WorkspaceId);
        command.Parameters.AddWithValue("layer_id", NpgsqlDbType.Text, target.LayerId);
        return command;
    }

    private static void AddActorIdentity(NpgsqlCommand command, WorkspaceMembershipActor actor)
    {
        command.Parameters.AddWithValue("actor_issuer", NpgsqlDbType.Text, actor.Issuer);
        command.Parameters.AddWithValue("actor_subject", NpgsqlDbType.Text, actor.Subject);
    }

    private static void AddProfile(NpgsqlCommand command, WorkspaceLayerProfile profile)
    {
        command.Parameters.AddWithValue("geometry_type", NpgsqlDbType.Text, profile.GeometryType.ToString());
        command.Parameters.AddWithValue("source_crs", NpgsqlDbType.Text, profile.SourceCrs);
        command.Parameters.AddWithValue("west", NpgsqlDbType.Double, profile.Bounds.West);
        command.Parameters.AddWithValue("south", NpgsqlDbType.Double, profile.Bounds.South);
        command.Parameters.AddWithValue("east", NpgsqlDbType.Double, profile.Bounds.East);
        command.Parameters.AddWithValue("north", NpgsqlDbType.Double, profile.Bounds.North);
        command.Parameters.AddWithValue("attribution_license", NpgsqlDbType.Text, profile.Attribution.License);
        command.Parameters.AddWithValue("attribution_source", NpgsqlDbType.Text, profile.Attribution.Source);
    }

    private static void AddSettings(NpgsqlCommand command, WorkspaceLayerSettings settings)
    {
        command.Parameters.AddWithValue("title", NpgsqlDbType.Text, settings.Title);
        command.Parameters.AddWithValue("description", NpgsqlDbType.Text, settings.Description);
        command.Parameters.AddWithValue("color", NpgsqlDbType.Text, settings.Color);
        command.Parameters.AddWithValue("opacity", NpgsqlDbType.Double, settings.Opacity);
    }

    private static bool CanDiscover(WorkspaceMembershipActor actor, bool administration) =>
        (!administration || actor.CanReadWorkspace) && Includes(actor.OperationMask, LayerOperation.Discover);

    private static bool Includes(int mask, LayerOperation operation) => (mask & (1 << (int)operation)) != 0;

    private static async Task<WorkspaceLayerResponse?> ReadOneAsync(NpgsqlCommand command, CancellationToken cancellationToken)
    {
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadLayer(reader) : null;
    }

    private static WorkspaceLayerResponse ReadLayer(NpgsqlDataReader reader) => new()
    {
        LayerId = reader.GetString(0),
        WorkspaceId = reader.GetGuid(1),
        Profile = new WorkspaceLayerProfile
        {
            GeometryType = Enum.Parse<LayerGeometryType>(reader.GetString(2)),
            SourceCrs = reader.GetString(3),
            Bounds = new LayerBounds
            {
                West = reader.GetDouble(4),
                South = reader.GetDouble(5),
                East = reader.GetDouble(6),
                North = reader.GetDouble(7)
            },
            Attribution = new LayerAttribution(reader.GetString(8), reader.GetString(9))
        },
        Settings = new WorkspaceLayerSettings
        {
            Title = reader.GetString(10),
            Description = reader.GetString(11),
            Color = reader.GetString(12),
            Opacity = reader.GetDouble(13)
        },
        State = (WorkspaceLayerPublicationState)reader.GetInt16(14),
        Version = reader.GetGuid(15)
    };

    private static LayerMetadata ToLayerMetadata(WorkspaceLayerResponse layer) => new()
    {
        Id = layer.LayerId,
        Title = layer.Settings.Title,
        Description = layer.Settings.Description,
        GeometryType = layer.Profile.GeometryType,
        Crs = "OGC:CRS84",
        Dimensions = 2,
        Bounds = layer.Profile.Bounds,
        Attribution = layer.Profile.Attribution,
        Delivery = new LayerDeliveryCapabilities { GeoJson = false, Wms = false, Wmts = false, Mvt = false },
        Permissions = new LayerPermissions { Discover = true, Query = false, Render = false, Edit = false }
    };

    private static Task AppendAsync(NpgsqlTransaction transaction, WorkspaceLayerTarget target, string action,
        WorkspaceMembershipActor actor, CancellationToken cancellationToken) =>
        AdminAuditStore.AppendAsync(transaction, new AdminAuditEvent
        {
            ActorIssuer = actor.Issuer,
            ActorSubject = actor.Subject,
            ActionCode = action,
            ResourceId = target.LayerId,
            WorkspaceId = target.WorkspaceId.ToString("D"),
            Outcome = AdminAuditOutcome.Succeeded,
            CorrelationId = actor.CorrelationId
        }, cancellationToken);

    private sealed record LayerPage(IReadOnlyList<WorkspaceLayerResponse> Layers, string? NextCursor);

    private readonly record struct LayerChange(Guid Version, string Action);
}
