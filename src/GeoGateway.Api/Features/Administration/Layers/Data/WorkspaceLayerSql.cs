namespace GeoGateway.Api.Features.Administration.Layers.Data;

internal static class WorkspaceLayerSql
{
    private const string Columns = """
        c.layer_id, c.workspace_id, c.geometry_type, c.source_crs,
        c.west, c.south, c.east, c.north, c.attribution_license, c.attribution_source,
        c.title, c.description, c.color, c.opacity, c.state, c.version
        """;

    private const string Selection = "SELECT " + Columns + "\n";
    private const string Returning = "\nRETURNING " + Columns;

    private const string IsAdministrator = """
        EXISTS (
            SELECT 1 FROM workspace_directory.members AS m
            WHERE m.workspace_id = @workspace_id AND m.role = 2
                AND m.identity_key = workspace_directory.member_identity_key(@actor_issuer, @actor_subject)
                AND m.issuer = @actor_issuer AND m.subject = @actor_subject
        )
        """;

    internal const string List = Selection + """
        FROM workspace_directory.workspaces AS w
        JOIN workspace_directory.members AS m ON m.workspace_id = w.workspace_id
        LEFT JOIN LATERAL (
            SELECT cfg.*
            FROM workspace_directory.layer_catalog AS cfg
            JOIN workspace_directory.layer_grants AS g
                ON g.workspace_id = cfg.workspace_id AND g.layer_id = cfg.layer_id
                   AND g.member_id = m.member_id AND g.operation = 0
            WHERE cfg.workspace_id = w.workspace_id AND cfg.layer_id > @after
                AND (@administration OR cfg.state = 2)
            ORDER BY cfg.layer_id
            LIMIT @limit
        ) AS c ON TRUE
        WHERE w.workspace_id = @workspace_id AND w.state = 1
            AND (NOT @administration OR m.role = 2)
            AND m.identity_key = workspace_directory.member_identity_key(@actor_issuer, @actor_subject)
            AND m.issuer = @actor_issuer AND m.subject = @actor_subject
        ORDER BY c.layer_id
        """;

    internal const string Get = Selection + """
        FROM workspace_directory.workspace_layers AS l
        JOIN workspace_directory.layer_catalog AS c
            ON c.workspace_id = l.workspace_id AND c.layer_id = l.layer_id
        JOIN workspace_directory.workspaces AS w ON w.workspace_id = l.workspace_id
        JOIN workspace_directory.members AS m ON m.workspace_id = l.workspace_id
        JOIN workspace_directory.layer_grants AS g
            ON g.workspace_id = l.workspace_id AND g.layer_id = l.layer_id
               AND g.member_id = m.member_id AND g.operation = 0
        WHERE l.layer_id = @layer_id AND w.state = 1
            AND (@workspace_id IS NULL OR c.workspace_id = @workspace_id)
            AND (@administration OR c.state = 2) AND (NOT @administration OR m.role = 2)
            AND m.identity_key = workspace_directory.member_identity_key(@actor_issuer, @actor_subject)
            AND m.issuer = @actor_issuer AND m.subject = @actor_subject
        """;

    internal const string LockWorkspace = """
        SELECT state FROM workspace_directory.workspaces
        WHERE workspace_id = @workspace_id AND (@registration OR
        """ + " " + IsAdministrator + ") FOR UPDATE";

    internal const string CanEdit = """
        SELECT EXISTS (
            SELECT 1 FROM workspace_directory.members AS m
            JOIN workspace_directory.layer_grants AS g
                ON g.workspace_id = m.workspace_id AND g.member_id = m.member_id
            WHERE m.workspace_id = @workspace_id AND m.role = 2
                AND g.layer_id = @layer_id AND g.operation = 3
                AND m.identity_key = workspace_directory.member_identity_key(@actor_issuer, @actor_subject)
                AND m.issuer = @actor_issuer AND m.subject = @actor_subject
        )
        """;

    internal const string RegisterOwnership = """
        INSERT INTO workspace_directory.workspace_layers (workspace_id, layer_id)
        VALUES (@workspace_id, @layer_id)
        ON CONFLICT (layer_id) DO NOTHING
        """;

    internal const string RegisterCatalog = """
        INSERT INTO workspace_directory.layer_catalog AS c
            (workspace_id, layer_id, geometry_type, source_crs, west, south, east, north, attribution_license, attribution_source,
             title, description, color, opacity)
        SELECT l.workspace_id, l.layer_id, @geometry_type, @source_crs, @west, @south, @east, @north,
               @attribution_license, @attribution_source, @title, @description, @color, @opacity
        FROM workspace_directory.workspace_layers AS l
        WHERE l.workspace_id = @workspace_id AND l.layer_id = @layer_id
        ON CONFLICT (workspace_id, layer_id) DO NOTHING
        """ + Returning;

    internal const string UpdateSettings = """
        UPDATE workspace_directory.layer_catalog AS c
        SET title = @title, description = @description, color = @color, opacity = @opacity
        WHERE c.workspace_id = @workspace_id AND c.layer_id = @layer_id AND c.version = @version
        """ + Returning;

    internal const string ChangePublication = """
        UPDATE workspace_directory.layer_catalog AS c
        SET state = @state
        WHERE c.workspace_id = @workspace_id AND c.layer_id = @layer_id AND c.version = @version AND c.state <> @state
        """ + Returning;

    internal const string GetVersion = """
        SELECT version FROM workspace_directory.layer_catalog
        WHERE workspace_id = @workspace_id AND layer_id = @layer_id
        """;
}
