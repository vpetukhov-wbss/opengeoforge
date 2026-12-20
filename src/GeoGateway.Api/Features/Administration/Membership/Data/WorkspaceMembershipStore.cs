using System.Data;
using GeoGateway.Api.Features.AccessControl.Authorization;
using GeoGateway.Api.Features.Administration.Audit;
using GeoGateway.Api.Features.Administration.Workspaces.Data;
using Npgsql;
using NpgsqlTypes;
using OpenGeoForge.Contracts.Administration.Membership.Models;
using OpenGeoForge.Contracts.Administration.Membership.Requests;
using OpenGeoForge.Contracts.Administration.Membership.Responses;
using OpenGeoForge.Contracts.Administration.Workspaces.Models;
using OpenGeoForge.Contracts.Catalog.Models;

namespace GeoGateway.Api.Features.Administration.Membership.Data;

internal sealed class WorkspaceMembershipStore(WorkspaceDirectoryStore directory)
{
    internal bool Enabled => directory.Enabled;

    internal async Task<WorkspaceMemberPage?> ListMembersAsync(Guid workspaceId, WorkspaceAccessPageRequest page,
        WorkspaceMembershipActor actor, CancellationToken cancellationToken)
    {
        if (!CanRead(actor))
        {
            return null;
        }

        await using var connection = await directory.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(WorkspaceMembershipSql.ListMembers, connection);
        AddPageParameters(command, workspaceId, page, actor);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var members = new List<WorkspaceMember>(page.Size);
        do
        {
            if (reader.IsDBNull(0))
            {
                break;
            }
            if (members.Count == page.Size)
            {
                return new WorkspaceMemberPage { Members = members.AsReadOnly(), NextCursor = members[^1].Id };
            }
            members.Add(ReadMember(reader));
        }
        while (await reader.ReadAsync(cancellationToken));

        return new WorkspaceMemberPage { Members = members.AsReadOnly() };
    }

    internal async Task<WorkspaceLayerGrantPage?> ListLayerGrantsAsync(Guid workspaceId, string layerId,
        WorkspaceAccessPageRequest page, WorkspaceMembershipActor actor, CancellationToken cancellationToken)
    {
        if (!CanRead(actor))
        {
            return null;
        }

        await using var connection = await directory.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(WorkspaceMembershipSql.ListGrants, connection);
        AddPageParameters(command, workspaceId, page, actor);
        command.Parameters.AddWithValue("layer_id", NpgsqlDbType.Text, layerId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var grants = new List<WorkspaceLayerGrant>(page.Size);
        do
        {
            if (reader.IsDBNull(0))
            {
                break;
            }
            if (grants.Count == page.Size)
            {
                return new WorkspaceLayerGrantPage { Grants = grants.AsReadOnly(), NextCursor = grants[^1].MemberId };
            }
            grants.Add(new WorkspaceLayerGrant
            {
                MemberId = reader.GetGuid(0),
                Permissions = ToPermissions(reader.GetInt32(1))
            });
        }
        while (await reader.ReadAsync(cancellationToken));

        return new WorkspaceLayerGrantPage { Grants = grants.AsReadOnly() };
    }

    internal Task<WorkspaceAccessMutation> AddMemberAsync(Guid workspaceId, CreateWorkspaceMemberRequest create,
        WorkspaceMembershipActor actor, CancellationToken cancellationToken) =>
        !Enum.IsDefined(create.Role) || (!actor.CanDelegatePlatform && create.Role != WorkspaceMemberRole.Member)
            ? Task.FromResult(new WorkspaceAccessMutation(WorkspaceAccessMutationStatus.Denied))
            : WriteAsync(workspaceId, actor, transaction => InsertMemberAsync(transaction, workspaceId, create, actor, cancellationToken), cancellationToken);

    internal Task<WorkspaceAccessMutation> RevokeMemberAsync(Guid workspaceId, Guid memberId,
        WorkspaceMembershipActor actor, CancellationToken cancellationToken) =>
        WriteAsync(workspaceId, actor, async transaction =>
        {
            await using var command = Command(transaction, WorkspaceMembershipSql.RevokeMember, workspaceId);
            command.Parameters.AddWithValue("member_id", NpgsqlDbType.Uuid, memberId);
            command.Parameters.AddWithValue("platform_delegate", NpgsqlDbType.Boolean, actor.CanDelegatePlatform);
            if (await command.ExecuteScalarAsync(cancellationToken) is not Guid)
            {
                return new(WorkspaceAccessMutationStatus.Missing);
            }
            await AppendAsync(transaction, workspaceId, "workspace.member.revoked", memberId.ToString("D"), actor, cancellationToken);
            return new(WorkspaceAccessMutationStatus.Applied);
        }, cancellationToken);

    internal Task<WorkspaceAccessMutation> SetGrantAsync(WorkspaceGrantTarget target, LayerOperation operation, bool granted,
        WorkspaceMembershipActor actor, CancellationToken cancellationToken) =>
        !Enum.IsDefined(operation) || !Includes(actor.OperationMask, operation)
            ? Task.FromResult(new WorkspaceAccessMutation(WorkspaceAccessMutationStatus.Denied))
            : WriteAsync(target.WorkspaceId, actor, transaction => ChangeGrantAsync(transaction, new(target, operation, granted), actor, cancellationToken),
                cancellationToken);

    internal async Task<WorkspaceLayerAccess?> GetLayerAccessAsync(string layerId, WorkspaceMembershipActor actor,
        CancellationToken cancellationToken)
    {
        if (!Enabled)
        {
            return null;
        }
        await using var connection = await directory.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(WorkspaceMembershipSql.GetLayerAccess, connection);
        command.Parameters.AddWithValue("layer_id", NpgsqlDbType.Text, layerId);
        AddActorIdentity(command, actor);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? new WorkspaceLayerAccess(reader.GetGuid(0), reader.GetInt32(1) & actor.OperationMask)
            : null;
    }

    internal async Task<IReadOnlyDictionary<string, string>> ReadWorkspacesAsync(WorkspaceMembershipActor actor,
        CancellationToken cancellationToken)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!Enabled || !actor.CanReadWorkspace)
        {
            return names;
        }

        await using var connection = await directory.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(WorkspaceMembershipSql.ReadAdministratorWorkspaces, connection);
        AddActorIdentity(command, actor);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            names.Add(reader.GetGuid(0).ToString("D"), reader.GetString(1));
        }
        return names;
    }

    private async Task<WorkspaceAccessMutation> WriteAsync(Guid workspaceId, WorkspaceMembershipActor actor,
        Func<NpgsqlTransaction, Task<WorkspaceAccessMutation>> write, CancellationToken cancellationToken)
    {
        if (!actor.CanDelegatePlatform && !actor.CanWriteWorkspace)
        {
            return new(WorkspaceAccessMutationStatus.Denied);
        }

        await using var connection = await directory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await using var workspace = Command(transaction, WorkspaceMembershipSql.LockWorkspace, workspaceId);
        workspace.Parameters.AddWithValue("platform_delegate", NpgsqlDbType.Boolean, actor.CanDelegatePlatform);
        AddActorIdentity(workspace, actor);
        if (await workspace.ExecuteScalarAsync(cancellationToken) is not short state)
        {
            return new(actor.CanDelegatePlatform ? WorkspaceAccessMutationStatus.Missing : WorkspaceAccessMutationStatus.Denied);
        }

        // A revocation may have committed while this statement was waiting on the workspace lock.
        // Confirm live authority under that lock with a fresh READ COMMITTED statement.
        if (!actor.CanDelegatePlatform)
        {
            await using var administrator = Command(transaction, WorkspaceMembershipSql.CheckAdministrator, workspaceId);
            AddActorIdentity(administrator, actor);
            if (await administrator.ExecuteScalarAsync(cancellationToken) is not true)
            {
                return new(WorkspaceAccessMutationStatus.Denied);
            }
        }

        if (state != (short)WorkspaceState.Active)
        {
            return new(WorkspaceAccessMutationStatus.Paused);
        }

        var result = await write(transaction);
        if (result.Status == WorkspaceAccessMutationStatus.Applied)
        {
            await transaction.CommitAsync(cancellationToken);
        }
        return result;
    }

    private static async Task<WorkspaceAccessMutation> InsertMemberAsync(NpgsqlTransaction transaction, Guid workspaceId,
        CreateWorkspaceMemberRequest create, WorkspaceMembershipActor actor, CancellationToken cancellationToken)
    {
        await using var insert = Command(transaction, WorkspaceMembershipSql.InsertMember, workspaceId);
        insert.Parameters.AddWithValue("role", NpgsqlDbType.Smallint, (short)create.Role);
        AddMemberIdentity(insert, create);
        var added = await ReadOneMemberAsync(insert, cancellationToken);
        if (added is not null)
        {
            await AppendAsync(transaction, workspaceId, "workspace.member.added", added.Id.ToString("D"), actor, cancellationToken);
            return new(WorkspaceAccessMutationStatus.Applied, added);
        }

        await using var find = Command(transaction, WorkspaceMembershipSql.FindMemberByIdentity, workspaceId);
        AddMemberIdentity(find, create);
        var existing = await ReadOneMemberAsync(find, cancellationToken);
        return existing?.Role == create.Role
            ? new(WorkspaceAccessMutationStatus.Unchanged, existing)
            : new(WorkspaceAccessMutationStatus.Conflict);
    }

    private static async Task<WorkspaceAccessMutation> ChangeGrantAsync(NpgsqlTransaction transaction, GrantChange change,
        WorkspaceMembershipActor actor, CancellationToken cancellationToken)
    {
        var target = change.Target;
        await using var layer = Command(transaction, WorkspaceMembershipSql.CanChangeLayerGrant, target.WorkspaceId);
        layer.Parameters.AddWithValue("layer_id", NpgsqlDbType.Text, target.LayerId);
        layer.Parameters.AddWithValue("operation", NpgsqlDbType.Smallint, (short)change.Operation);
        layer.Parameters.AddWithValue("platform_delegate", NpgsqlDbType.Boolean, actor.CanDelegatePlatform);
        AddActorIdentity(layer, actor);
        if (await layer.ExecuteScalarAsync(cancellationToken) is not true)
        {
            return new(actor.CanDelegatePlatform ? WorkspaceAccessMutationStatus.Missing : WorkspaceAccessMutationStatus.Denied);
        }

        await using var member = Command(transaction, WorkspaceMembershipSql.GrantTargetExists, target.WorkspaceId);
        member.Parameters.AddWithValue("member_id", NpgsqlDbType.Uuid, target.MemberId);
        member.Parameters.AddWithValue("platform_delegate", NpgsqlDbType.Boolean, actor.CanDelegatePlatform);
        if (await member.ExecuteScalarAsync(cancellationToken) is not true)
        {
            return new(WorkspaceAccessMutationStatus.Missing);
        }

        var sql = change.Granted ? WorkspaceMembershipSql.AddGrant : WorkspaceMembershipSql.RemoveGrant;
        await using var mutation = Command(transaction, sql, target.WorkspaceId);
        mutation.Parameters.AddWithValue("layer_id", NpgsqlDbType.Text, target.LayerId);
        mutation.Parameters.AddWithValue("member_id", NpgsqlDbType.Uuid, target.MemberId);
        mutation.Parameters.AddWithValue("operation", NpgsqlDbType.Smallint, (short)change.Operation);
        if (await mutation.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            return new(WorkspaceAccessMutationStatus.Unchanged);
        }

        var operation = change.Operation.ToString().ToLowerInvariant();
        var action = change.Granted ? "granted" : "revoked";
        await AppendAsync(transaction, target.WorkspaceId, $"workspace.layer.{operation}.{action}",
            $"{target.LayerId}_{target.MemberId:D}", actor, cancellationToken);
        return new(WorkspaceAccessMutationStatus.Applied);
    }

    private static NpgsqlCommand Command(NpgsqlTransaction transaction, string sql, Guid workspaceId)
    {
        var command = new NpgsqlCommand(sql, transaction.Connection, transaction);
        command.Parameters.AddWithValue("workspace_id", NpgsqlDbType.Uuid, workspaceId);
        return command;
    }

    private static void AddPageParameters(NpgsqlCommand command, Guid workspaceId, WorkspaceAccessPageRequest page,
        WorkspaceMembershipActor actor)
    {
        command.Parameters.AddWithValue("workspace_id", NpgsqlDbType.Uuid, workspaceId);
        command.Parameters.AddWithValue("after", NpgsqlDbType.Uuid, page.After ?? Guid.Empty);
        command.Parameters.AddWithValue("limit", NpgsqlDbType.Integer, page.Size + 1);
        command.Parameters.AddWithValue("platform_read", NpgsqlDbType.Boolean, actor.CanReadPlatform || actor.CanDelegatePlatform);
        command.Parameters.AddWithValue("workspace_read", NpgsqlDbType.Boolean, actor.CanReadWorkspace);
        AddActorIdentity(command, actor);
    }

    private static void AddActorIdentity(NpgsqlCommand command, WorkspaceMembershipActor actor)
    {
        command.Parameters.AddWithValue("actor_issuer", NpgsqlDbType.Text, actor.Issuer);
        command.Parameters.AddWithValue("actor_subject", NpgsqlDbType.Text, actor.Subject);
    }

    private static void AddMemberIdentity(NpgsqlCommand command, CreateWorkspaceMemberRequest create)
    {
        command.Parameters.AddWithValue("issuer", NpgsqlDbType.Text, create.Issuer);
        command.Parameters.AddWithValue("subject", NpgsqlDbType.Text, create.Subject);
    }

    private static bool CanRead(WorkspaceMembershipActor actor) =>
        actor.CanDelegatePlatform || actor.CanReadPlatform || actor.CanReadWorkspace;

    private static bool Includes(int mask, LayerOperation operation) => (mask & (1 << (int)operation)) != 0;

    internal static LayerPermissions ToPermissions(int mask) => new()
    {
        Discover = Includes(mask, LayerOperation.Discover),
        Query = Includes(mask, LayerOperation.Query),
        Render = Includes(mask, LayerOperation.Render),
        Edit = Includes(mask, LayerOperation.Edit)
    };

    private static async Task<WorkspaceMember?> ReadOneMemberAsync(NpgsqlCommand command, CancellationToken cancellationToken)
    {
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadMember(reader) : null;
    }

    private static WorkspaceMember ReadMember(NpgsqlDataReader reader) => new()
    {
        Id = reader.GetGuid(0),
        Issuer = reader.GetString(1),
        Subject = reader.GetString(2),
        Role = (WorkspaceMemberRole)reader.GetInt16(3)
    };

    private static Task AppendAsync(NpgsqlTransaction transaction, Guid workspaceId, string action, string resourceId,
        WorkspaceMembershipActor actor, CancellationToken cancellationToken) =>
        AdminAuditStore.AppendAsync(transaction, new AdminAuditEvent
        {
            ActorIssuer = actor.Issuer,
            ActorSubject = actor.Subject,
            ActionCode = action,
            ResourceId = resourceId,
            WorkspaceId = workspaceId.ToString("D"),
            Outcome = AdminAuditOutcome.Succeeded,
            CorrelationId = actor.CorrelationId
        }, cancellationToken);

    private readonly record struct GrantChange(WorkspaceGrantTarget Target, LayerOperation Operation, bool Granted);
}
