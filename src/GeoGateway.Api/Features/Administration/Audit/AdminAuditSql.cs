namespace GeoGateway.Api.Features.Administration.Audit;

internal static class AdminAuditSql
{
    internal const string Append = """
        INSERT INTO administrative_audit.events
            (actor_issuer, actor_subject, action_code, resource_id, workspace_id, outcome, correlation_id)
        VALUES (@issuer, @subject, @action, @resource, @workspace, @outcome, @correlation)
        """;

    internal const string CheckWorkspaceAdministrator = """
        SELECT EXISTS (
            SELECT 1 FROM workspace_directory.workspaces w
            JOIN workspace_directory.members m USING (workspace_id)
            WHERE w.workspace_id = @workspace_id AND w.state = 1 AND m.role = 2
                AND m.identity_key = workspace_directory.member_identity_key(@issuer, @subject)
                AND m.issuer = @issuer AND m.subject = @subject
        )
        """;

    private const string Read = """
        SELECT event_id, recorded_at, schema_version, actor_issuer, actor_subject,
            action_code, resource_id, workspace_id, outcome, correlation_id
        FROM administrative_audit.events

        """;

    internal const string ReadPlatform = Read + """
        WHERE event_id <= @at_or_before
        ORDER BY event_id DESC
        LIMIT @limit
        """;

    internal const string ReadWorkspace = Read + """
        WHERE workspace_id = @workspace AND event_id <= @at_or_before
        ORDER BY event_id DESC
        LIMIT @limit
        """;
}
