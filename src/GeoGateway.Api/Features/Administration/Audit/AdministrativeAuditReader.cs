using System.Data;
using GeoGateway.Api.Features.Administration.Membership.Data;
using GeoGateway.Api.Features.Administration.Workspaces.Configuration;
using Microsoft.Extensions.Options;
using Npgsql;
using NpgsqlTypes;

namespace GeoGateway.Api.Features.Administration.Audit;

internal sealed class AdministrativeAuditReader : IAsyncDisposable
{
    private readonly NpgsqlDataSource? dataSource;
    internal bool Enabled => dataSource is not null;

    public AdministrativeAuditReader(IOptions<WorkspaceDirectoryOptions> options)
    {
        var configuration = options.Value;
        if (!configuration.Enabled || string.IsNullOrEmpty(configuration.AuditReaderPasswordFile))
        {
            return;
        }
        var settings = new NpgsqlConnectionStringBuilder
        {
            Host = configuration.Host,
            Port = configuration.Port,
            Database = "opengeoforge",
            Username = "opengeoforge_audit_api",
            SslMode = configuration.UseTls ? SslMode.VerifyFull : SslMode.Disable,
            GssEncryptionMode = GssEncryptionMode.Disable,
            Timeout = 2,
            CommandTimeout = 3,
            CancellationTimeout = 1000,
            MaxPoolSize = 4,
            IncludeErrorDetail = false,
            LogParameters = false,
            Options = "-c statement_timeout=2500 -c lock_timeout=1500"
        };
        var builder = new NpgsqlDataSourceBuilder(settings.ConnectionString);
        builder.UsePasswordProvider(_ => throw new NotSupportedException("Audit requires asynchronous connections."),
            async (_, cancellation) => (await File.ReadAllTextAsync(configuration.AuditReaderPasswordFile, cancellation)).Trim());
        dataSource = builder.Build();
    }

    internal async Task CheckReadinessAsync(CancellationToken cancellationToken)
    {
        if (dataSource is null)
        {
            return;
        }
        await using var command = dataSource.CreateCommand("SELECT event_id FROM administrative_audit.events LIMIT 0");
        await command.ExecuteScalarAsync(cancellationToken);
    }

    internal async Task<AdminAuditPage> ReadPlatformAsync(AdminAuditPageRequest page, CancellationToken cancellation)
    {
        await using var connection = await DataSource.OpenConnectionAsync(cancellation);
        return await AdminAuditStore.ReadPlatformAsync(connection, page, cancellation);
    }

    internal async Task<AdminAuditPage?> ReadWorkspaceAsync(Guid workspaceId, WorkspaceMembershipActor actor,
        AdminAuditPageRequest page, CancellationToken cancellation)
    {
        if (!actor.CanReadWorkspace)
        {
            return null;
        }
        await using var connection = await DataSource.OpenConnectionAsync(cancellation);
        // Both the live assignment check and the journal read use a single read-only snapshot.
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellation);
        await using var command = new NpgsqlCommand(AdminAuditSql.CheckWorkspaceAdministrator, connection, transaction);
        command.Parameters.AddWithValue("workspace_id", NpgsqlDbType.Uuid, workspaceId);
        command.Parameters.AddWithValue("issuer", NpgsqlDbType.Text, actor.Issuer);
        command.Parameters.AddWithValue("subject", NpgsqlDbType.Text, actor.Subject);
        if (await command.ExecuteScalarAsync(cancellation) is not true)
        {
            return null;
        }
        var result = await AdminAuditStore.ReadWorkspaceAsync(connection, workspaceId.ToString("D"), page, cancellation, transaction);
        await transaction.CommitAsync(cancellation);
        return result;
    }

    private NpgsqlDataSource DataSource => dataSource ?? throw new InvalidOperationException("Audit reader is disabled.");

    public async ValueTask DisposeAsync()
    {
        if (dataSource is not null)
        {
            await dataSource.DisposeAsync();
        }
    }
}
