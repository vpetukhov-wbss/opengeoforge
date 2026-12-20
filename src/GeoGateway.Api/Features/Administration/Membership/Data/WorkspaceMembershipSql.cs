namespace GeoGateway.Api.Features.Administration.Membership.Data;

internal static class WorkspaceMembershipSql
{
    private const string IsAdministrator = """
        EXISTS (
            SELECT 1 FROM workspace_directory.members AS a
            WHERE a.workspace_id = @workspace_id AND a.role = 2
                AND a.identity_key = workspace_directory.member_identity_key(@actor_issuer, @actor_subject)
                AND a.issuer = @actor_issuer AND a.subject = @actor_subject
        )
        """;

    private const string CanRead = "(@platform_read OR (w.state = 1 AND @workspace_read AND " + IsAdministrator + "))";

    internal const string ListMembers = """
        SELECT page.member_id, page.issuer, page.subject, page.role
        FROM workspace_directory.workspaces AS w
        LEFT JOIN LATERAL (
            SELECT m.member_id, m.issuer, m.subject, m.role
            FROM workspace_directory.members AS m
            WHERE m.workspace_id = w.workspace_id AND m.member_id > @after
            ORDER BY m.member_id
            LIMIT @limit
        ) AS page ON TRUE
        WHERE w.workspace_id = @workspace_id AND
        """ + " " + CanRead + "\nORDER BY page.member_id";

    internal const string ListGrants = """
        SELECT page.member_id, page.operation_mask
        FROM workspace_directory.workspaces AS w
        JOIN workspace_directory.workspace_layers AS l USING (workspace_id)
        LEFT JOIN LATERAL (
            SELECT g.member_id, bit_or(1 << g.operation) AS operation_mask
            FROM workspace_directory.layer_grants AS g
            WHERE g.workspace_id = l.workspace_id AND g.layer_id = l.layer_id AND g.member_id > @after
            GROUP BY g.member_id
            ORDER BY g.member_id
            LIMIT @limit
        ) AS page ON TRUE
        WHERE w.workspace_id = @workspace_id AND l.layer_id = @layer_id AND
        """ + " " + CanRead + "\nORDER BY page.member_id";

    internal const string LockWorkspace = """
        SELECT state FROM workspace_directory.workspaces
        WHERE workspace_id = @workspace_id AND (@platform_delegate OR
        """ + " " + IsAdministrator + ") FOR UPDATE";

    internal const string CheckAdministrator = "SELECT " + IsAdministrator;

    internal const string InsertMember = """
        INSERT INTO workspace_directory.members (workspace_id, issuer, subject, role)
        VALUES (@workspace_id, @issuer, @subject, @role)
        ON CONFLICT (workspace_id, identity_key) DO NOTHING
        RETURNING member_id, issuer, subject, role
        """;

    internal const string FindMemberByIdentity = """
        SELECT member_id, issuer, subject, role
        FROM workspace_directory.members
        WHERE workspace_id = @workspace_id
            AND identity_key = workspace_directory.member_identity_key(@issuer, @subject)
            AND issuer = @issuer AND subject = @subject
        """;

    internal const string RevokeMember = """
        DELETE FROM workspace_directory.members
        WHERE workspace_id = @workspace_id AND member_id = @member_id AND (@platform_delegate OR role = 1)
        RETURNING member_id
        """;

    internal const string CanChangeLayerGrant = """
        SELECT EXISTS (
            SELECT 1 FROM workspace_directory.workspace_layers AS l
            WHERE l.layer_id = @layer_id AND l.workspace_id = @workspace_id
                AND (@platform_delegate OR EXISTS (
                    SELECT 1 FROM workspace_directory.members AS a
                    JOIN workspace_directory.layer_grants AS g USING (workspace_id, member_id)
                    WHERE a.workspace_id = l.workspace_id AND g.layer_id = l.layer_id
                        AND a.identity_key = workspace_directory.member_identity_key(@actor_issuer, @actor_subject)
                        AND a.issuer = @actor_issuer AND a.subject = @actor_subject AND a.role = 2
                        AND g.operation = @operation
                ))
        )
        """;

    internal const string GrantTargetExists = """
        SELECT EXISTS (
            SELECT 1 FROM workspace_directory.members
            WHERE workspace_id = @workspace_id AND member_id = @member_id
                AND (@platform_delegate OR role = 1)
        )
        """;

    internal const string AddGrant = """
        INSERT INTO workspace_directory.layer_grants (workspace_id, layer_id, member_id, operation)
        VALUES (@workspace_id, @layer_id, @member_id, @operation)
        ON CONFLICT (workspace_id, layer_id, member_id, operation) DO NOTHING
        """;

    internal const string RemoveGrant = """
        DELETE FROM workspace_directory.layer_grants
        WHERE workspace_id = @workspace_id AND layer_id = @layer_id AND member_id = @member_id AND operation = @operation
        """;

    internal const string GetLayerAccess = """
        SELECT l.workspace_id, COALESCE(bit_or(1 << g.operation), 0) AS operation_mask
        FROM workspace_directory.workspace_layers AS l
        JOIN workspace_directory.workspaces AS w USING (workspace_id)
        JOIN workspace_directory.members AS m USING (workspace_id)
        LEFT JOIN workspace_directory.layer_grants AS g
            ON g.workspace_id = l.workspace_id AND g.layer_id = l.layer_id AND g.member_id = m.member_id
        WHERE l.layer_id = @layer_id AND w.state = 1
            AND m.identity_key = workspace_directory.member_identity_key(@actor_issuer, @actor_subject)
            AND m.issuer = @actor_issuer AND m.subject = @actor_subject
        GROUP BY l.workspace_id
        """;

    internal const string ReadAdministratorWorkspaces = """
        SELECT w.workspace_id, w.display_name
        FROM workspace_directory.workspaces AS w
        JOIN workspace_directory.members AS m USING (workspace_id)
        WHERE w.state = 1 AND m.role = 2
            AND m.identity_key = workspace_directory.member_identity_key(@actor_issuer, @actor_subject)
            AND m.issuer = @actor_issuer AND m.subject = @actor_subject
        ORDER BY w.workspace_id
        LIMIT 64
        """;
}
