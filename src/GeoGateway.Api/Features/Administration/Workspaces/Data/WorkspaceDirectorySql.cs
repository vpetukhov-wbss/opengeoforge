using Npgsql;
using NpgsqlTypes;
using OpenGeoForge.Contracts.Administration.Workspaces.Models;
using OpenGeoForge.Contracts.Administration.Workspaces.Requests;

namespace GeoGateway.Api.Features.Administration.Workspaces.Data;

internal static class WorkspaceDirectorySql
{
    internal const string SlugConstraint = "workspaces_slug_key";
    private const string Columns = "workspace_id, slug, display_name, description, state, version, created_at, updated_at";
    private const string Select = "SELECT " + Columns + " FROM workspace_directory.workspaces";
    private const string Returning = "\nRETURNING " + Columns;

    private const string Insert = """
        INSERT INTO workspace_directory.workspaces (slug, display_name, description)
        VALUES (@slug, @display_name, @description)
        ON CONFLICT (slug) DO NOTHING
        """ + Returning;

    private const string Update = """
        UPDATE workspace_directory.workspaces
        SET slug = @slug, display_name = @display_name, description = @description
        WHERE workspace_id = @workspace_id AND version = @version
        """ + Returning;

    private const string SetState = """
        UPDATE workspace_directory.workspaces
        SET state = @state
        WHERE workspace_id = @workspace_id AND version = @version AND state <> @state
        """ + Returning;

    internal static NpgsqlCommand List(NpgsqlDataSource dataSource, WorkspacePageRequest page)
    {
        var command = dataSource.CreateCommand(Select + " WHERE workspace_id > @after ORDER BY workspace_id LIMIT @limit");
        command.Parameters.AddWithValue("after", NpgsqlDbType.Uuid, page.After ?? Guid.Empty);
        command.Parameters.AddWithValue("limit", NpgsqlDbType.Integer, page.Size + 1);
        return command;
    }

    internal static NpgsqlCommand Find(NpgsqlConnection connection, Guid id, NpgsqlTransaction? transaction = null)
    {
        var command = new NpgsqlCommand(Select + " WHERE workspace_id = @workspace_id", connection, transaction);
        command.Parameters.AddWithValue("workspace_id", NpgsqlDbType.Uuid, id);
        return command;
    }

    internal static NpgsqlCommand Create(NpgsqlTransaction transaction, WorkspaceMetadata metadata)
    {
        var command = new NpgsqlCommand(Insert, transaction.Connection, transaction);
        AddMetadata(command, metadata);
        return command;
    }

    internal static NpgsqlCommand Edit(NpgsqlTransaction transaction, Guid id, UpdateWorkspaceRequest update)
    {
        var command = VersionedCommand(Update, transaction, id, update.Version);
        AddMetadata(command, update.Metadata);
        return command;
    }

    internal static NpgsqlCommand ChangeState(NpgsqlTransaction transaction, Guid id, Guid version, WorkspaceState state)
    {
        var command = VersionedCommand(SetState, transaction, id, version);
        command.Parameters.AddWithValue("state", NpgsqlDbType.Smallint, (short)state);
        return command;
    }

    private static NpgsqlCommand VersionedCommand(string sql, NpgsqlTransaction transaction, Guid id, Guid version)
    {
        var command = new NpgsqlCommand(sql, transaction.Connection, transaction);
        command.Parameters.AddWithValue("workspace_id", NpgsqlDbType.Uuid, id);
        command.Parameters.AddWithValue("version", NpgsqlDbType.Uuid, version);
        return command;
    }

    private static void AddMetadata(NpgsqlCommand command, WorkspaceMetadata metadata)
    {
        command.Parameters.AddWithValue("slug", NpgsqlDbType.Text, metadata.Slug);
        command.Parameters.AddWithValue("display_name", NpgsqlDbType.Text, metadata.DisplayName);
        command.Parameters.AddWithValue("description", NpgsqlDbType.Text, (object?)metadata.Description ?? DBNull.Value);
    }
}
