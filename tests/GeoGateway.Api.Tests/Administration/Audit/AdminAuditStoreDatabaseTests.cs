using GeoGateway.Api.Features.Administration.Audit;
using Npgsql;
using Xunit;

namespace GeoGateway.Api.Tests.Administration.Audit;

public sealed class AdminAuditStoreDatabaseTests
{
    private static readonly AdminAuditEvent PlatformEvent = new()
    {
        ActorIssuer = "https://identity.example.invalid/ci",
        ActorSubject = "ci-operator",
        ActionCode = "platform.settings",
        ResourceId = "platform",
        Outcome = AdminAuditOutcome.Succeeded,
        CorrelationId = "ci-audit:1"
    };

    private static readonly AdminAuditEvent[] Events =
    [
        PlatformEvent,
        PlatformEvent with { WorkspaceId = "workspace-a", ResourceId = "layer-a1", ActionCode = "layer.publish" },
        PlatformEvent with { WorkspaceId = "workspace-b", ResourceId = "layer-b1", ActionCode = "layer.publish" },
        PlatformEvent with { WorkspaceId = "workspace-a", ResourceId = "layer-a2", ActionCode = "layer.publish", Outcome = AdminAuditOutcome.Denied }
    ];

    [AuditDatabaseFact]
    public async Task Writes_within_the_caller_transaction_and_enforces_audit_role_privileges()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var cancellation = limit.Token;
        await using var connection = await OpenAsync(cancellation);
        await using (var transaction = await connection.BeginTransactionAsync(cancellation))
        {
            await ExecuteAsync(transaction, "SET LOCAL ROLE opengeoforge_audit_reader", cancellation);
            Assert.Empty((await AdminAuditStore.ReadPlatformAsync(connection, new(1), cancellation)).Entries);
            await transaction.CommitAsync(cancellation);
        }

        await using (var transaction = await connection.BeginTransactionAsync(cancellation))
        {
            await ExecuteAsync(transaction, "SET LOCAL ROLE opengeoforge_audit_writer", cancellation);
            await AdminAuditStore.AppendAsync(transaction, PlatformEvent with { ResourceId = "rolled-back" }, cancellation);
            await transaction.RollbackAsync(cancellation);
        }

        await using (var transaction = await connection.BeginTransactionAsync(cancellation))
        {
            await ExecuteAsync(transaction, "SET LOCAL ROLE opengeoforge_audit_writer", cancellation);
            foreach (var entry in Events)
            {
                await AdminAuditStore.AppendAsync(transaction, entry, cancellation);
            }
            await transaction.CommitAsync(cancellation);
        }

        await VerifyPagesAsync(connection, cancellation);
        await VerifyPrivilegesAsync(connection, cancellation);
    }

    [AuditDatabaseFact]
    public async Task Reads_the_committed_audit_pages_after_database_restart()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await using var connection = await OpenAsync(limit.Token);
        await VerifyPagesAsync(connection, limit.Token);
    }

    private static async Task VerifyPagesAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await ExecuteAsync(transaction, "SET LOCAL ROLE opengeoforge_audit_reader", cancellationToken);
        var first = await AdminAuditStore.ReadPlatformAsync(connection, new(2), cancellationToken);
        Assert.Equal(Events.Reverse().Take(2), first.Entries.Select(row => row.Event));
        Assert.Equal(first.Entries[^1].EventId, first.NextBeforeEventId);
        Assert.True(first.Entries[0].EventId > first.Entries[1].EventId);
        Assert.All(first.Entries, row =>
        {
            Assert.Equal(1, row.SchemaVersion);
            Assert.Equal(TimeSpan.Zero, row.RecordedAt.Offset);
            Assert.True(row.RecordedAt > DateTimeOffset.UnixEpoch);
        });
        var second = await AdminAuditStore.ReadPlatformAsync(connection, new(2, first.NextBeforeEventId), cancellationToken);
        Assert.Equal(Events.Reverse().Skip(2), second.Entries.Select(row => row.Event));
        Assert.Null(second.NextBeforeEventId);

        var workspace = await AdminAuditStore.ReadWorkspaceAsync(connection, "workspace-a", new(1), cancellationToken);
        Assert.Equal(Events[3], Assert.Single(workspace.Entries).Event);
        Assert.NotNull(workspace.NextBeforeEventId);
        var older = await AdminAuditStore.ReadWorkspaceAsync(connection, "workspace-a", new(1, workspace.NextBeforeEventId), cancellationToken);
        Assert.Equal(Events[1], Assert.Single(older.Entries).Event);
        Assert.Null(older.NextBeforeEventId);
        var other = await AdminAuditStore.ReadWorkspaceAsync(connection, "workspace-b", new(4), cancellationToken);
        Assert.Equal(Events[2], Assert.Single(other.Entries).Event);
        var empty = await AdminAuditStore.ReadWorkspaceAsync(connection, "workspace-missing", new(4), cancellationToken);
        Assert.Empty(empty.Entries);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task VerifyPrivilegesAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        foreach (var statement in new[]
        {
            "SELECT event_id FROM administrative_audit.events",
            "UPDATE administrative_audit.events SET resource_id = 'denied'",
            "DELETE FROM administrative_audit.events",
            "TRUNCATE administrative_audit.events",
            "INSERT INTO administrative_audit.events (event_id) OVERRIDING SYSTEM VALUE VALUES (1)",
            "ALTER TABLE administrative_audit.events ADD COLUMN denied real"
        })
        {
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            await ExecuteAsync(transaction, "SET LOCAL ROLE opengeoforge_audit_writer", cancellationToken);
            var error = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(transaction, statement, cancellationToken));
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
        }

        await using (var malformed = await connection.BeginTransactionAsync(cancellationToken))
        {
            await ExecuteAsync(malformed, "SET LOCAL ROLE opengeoforge_audit_writer", cancellationToken);
            var error = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(malformed, """
                INSERT INTO administrative_audit.events
                    (actor_issuer, actor_subject, action_code, resource_id, workspace_id, outcome, correlation_id)
                VALUES ('https://identity.example.invalid', 'ci-operator', 'workspace.created', 'workspace-a', '*', 1, 'ci-audit:invalid')
                """, cancellationToken));
            Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        }

        await using var reader = await connection.BeginTransactionAsync(cancellationToken);
        await ExecuteAsync(reader, "SET LOCAL ROLE opengeoforge_audit_reader", cancellationToken);
        var denied = await Assert.ThrowsAsync<PostgresException>(() => AdminAuditStore.AppendAsync(reader, PlatformEvent, cancellationToken));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, denied.SqlState);
    }

    private static async Task<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var passwordFile = Environment.GetEnvironmentVariable(AuditDatabaseFactAttribute.PasswordFileVariable)
            ?? throw new InvalidOperationException("The private audit test password file is required.");
        var connectionString = new NpgsqlConnectionStringBuilder
        {
            Host = Environment.GetEnvironmentVariable("OGF_AUDIT_TEST_HOST") ?? "postgres",
            Port = int.Parse(Environment.GetEnvironmentVariable("OGF_AUDIT_TEST_PORT") ?? "5432", System.Globalization.CultureInfo.InvariantCulture),
            Database = "opengeoforge",
            Username = "opengeoforge_bootstrap",
            Password = (await File.ReadAllTextAsync(passwordFile, cancellationToken)).Trim(),
            IncludeErrorDetail = false,
            LogParameters = false,
            Pooling = false,
            SslMode = SslMode.Disable,
            GssEncryptionMode = GssEncryptionMode.Disable,
            Timeout = 5
        };
        var connection = new NpgsqlConnection(connectionString.ConnectionString);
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

    private static async Task ExecuteAsync(NpgsqlTransaction transaction, string sql, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, transaction.Connection, transaction);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
