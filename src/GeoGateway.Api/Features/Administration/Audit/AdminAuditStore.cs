using GeoGateway.Api.Features.Administration.Audit.Rules;
using GeoGateway.Api.Features.Administration.Rules;
using GeoGateway.Api.Validation;
using Npgsql;
using NpgsqlTypes;

namespace GeoGateway.Api.Features.Administration.Audit;

internal static class AdminAuditStore
{
    private const int CommandTimeoutSeconds = 3;
    private static readonly ValidatingRule<AdminAuditEvent> EventValidation = new(new AdminAuditActorRule(), new AdminAuditEventFieldsRule());
    private static readonly ValidatingRule<AdminAuditPageRequest> PageValidation = new(new AdminAuditPageRule());
    private static readonly ValidatingRule<string?> WorkspaceValidation = new(new WorkspaceIdRule());

    internal static async Task AppendAsync(NpgsqlTransaction transaction, AdminAuditEvent entry, CancellationToken cancellationToken)
    {
        var failures = EventValidation.Validate(entry);
        if (failures.Count != 0)
        {
            throw new ArgumentException(string.Join(" ", failures), nameof(entry));
        }

        var connection = transaction.Connection ?? throw new InvalidOperationException("An active audit transaction is required.");
        await using var command = new NpgsqlCommand(AdminAuditSql.Append, connection, transaction) { CommandTimeout = CommandTimeoutSeconds };
        command.Parameters.AddWithValue("issuer", NpgsqlDbType.Text, entry.ActorIssuer);
        command.Parameters.AddWithValue("subject", NpgsqlDbType.Text, entry.ActorSubject);
        command.Parameters.AddWithValue("action", NpgsqlDbType.Text, entry.ActionCode);
        command.Parameters.AddWithValue("resource", NpgsqlDbType.Text, entry.ResourceId);
        command.Parameters.AddWithValue("workspace", NpgsqlDbType.Text, (object?)entry.WorkspaceId ?? DBNull.Value);
        command.Parameters.AddWithValue("outcome", NpgsqlDbType.Smallint, (short)entry.Outcome);
        command.Parameters.AddWithValue("correlation", NpgsqlDbType.Text, entry.CorrelationId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    internal static Task<AdminAuditPage> ReadPlatformAsync(
        NpgsqlConnection connection, AdminAuditPageRequest page, CancellationToken cancellationToken) =>
        ReadAsync(connection, page, null, cancellationToken);

    internal static Task<AdminAuditPage> ReadWorkspaceAsync(
        NpgsqlConnection connection, string workspaceId, AdminAuditPageRequest page, CancellationToken cancellationToken, NpgsqlTransaction? transaction = null)
    {
        var failures = WorkspaceValidation.Validate(workspaceId);
        if (failures.Count != 0)
        {
            throw new ArgumentException(failures[0], nameof(workspaceId));
        }

        return ReadAsync(connection, page, workspaceId, cancellationToken, transaction);
    }

    private static async Task<AdminAuditPage> ReadAsync(
        NpgsqlConnection connection, AdminAuditPageRequest page, string? workspaceId, CancellationToken cancellationToken, NpgsqlTransaction? transaction = null)
    {
        var failures = PageValidation.Validate(page);
        if (failures.Count != 0)
        {
            throw new ArgumentException(failures[0], nameof(page));
        }

        await using var command = new NpgsqlCommand(workspaceId is null ? AdminAuditSql.ReadPlatform : AdminAuditSql.ReadWorkspace, connection, transaction)
        {
            CommandTimeout = CommandTimeoutSeconds
        };
        if (workspaceId is not null)
        {
            command.Parameters.AddWithValue("workspace", NpgsqlDbType.Text, workspaceId);
        }
        var atOrBefore = page.BeforeEventId is long before ? before - 1 : long.MaxValue;
        command.Parameters.AddWithValue("at_or_before", NpgsqlDbType.Bigint, atOrBefore);
        command.Parameters.AddWithValue("limit", NpgsqlDbType.Integer, page.Limit + 1);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var entries = new List<AdminAuditEntry>(page.Limit);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (entries.Count == page.Limit)
            {
                return new AdminAuditPage(entries.AsReadOnly(), entries[^1].EventId);
            }

            entries.Add(new AdminAuditEntry
            {
                EventId = reader.GetInt64(0),
                RecordedAt = reader.GetFieldValue<DateTimeOffset>(1),
                SchemaVersion = reader.GetInt16(2),
                Event = new AdminAuditEvent
                {
                    ActorIssuer = reader.GetString(3),
                    ActorSubject = reader.GetString(4),
                    ActionCode = reader.GetString(5),
                    ResourceId = reader.GetString(6),
                    WorkspaceId = reader.IsDBNull(7) ? null : reader.GetString(7),
                    Outcome = (AdminAuditOutcome)reader.GetInt16(8),
                    CorrelationId = reader.GetString(9)
                }
            });
        }

        return new AdminAuditPage(entries.AsReadOnly(), null);
    }
}
