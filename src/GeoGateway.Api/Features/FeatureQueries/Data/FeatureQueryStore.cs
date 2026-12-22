using System.Text.Json;
using GeoGateway.Api.Features.FeatureQueries.Configuration;
using GeoGateway.Api.Features.FeatureQueries.Pagination;
using GeoGateway.Api.Features.FeatureQueries.Requests;
using GeoGateway.Api.Features.FeatureQueries.Rules;
using GeoGateway.Api.Validation;
using Microsoft.Extensions.Options;
using Npgsql;
using OpenGeoForge.Contracts.FeatureQueries.Models;
using OpenGeoForge.Contracts.FeatureQueries.Responses;

namespace GeoGateway.Api.Features.FeatureQueries.Data;

internal sealed class FeatureQueryStore : IAsyncDisposable
{
    private static readonly ValidatingRule<IReadOnlyList<int>> VertexValidation = new(new PageVertexBudgetRule());
    private readonly NpgsqlDataSource? dataSource;

    internal bool Enabled => dataSource is not null;

    public FeatureQueryStore(IOptions<FeatureQueryOptions> options)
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
            Username = "opengeoforge_query_reader",
            SslMode = configuration.UseTls ? SslMode.VerifyFull : SslMode.Disable,
            GssEncryptionMode = GssEncryptionMode.Disable, // This profile uses a password and TLS, not Kerberos.
            Timeout = 2,
            CommandTimeout = 3,
            CancellationTimeout = 1000,
            MaxPoolSize = 8,
            IncludeErrorDetail = false,
            LogParameters = false,
            Options = "-c default_transaction_read_only=on -c statement_timeout=2000 -c lock_timeout=500"
        };
        var builder = new NpgsqlDataSourceBuilder(connection.ConnectionString);
        builder.UsePasswordProvider(
            _ => throw new NotSupportedException("Feature queries require asynchronous database connections."),
            async (_, cancellationToken) => (await File.ReadAllTextAsync(configuration.PasswordFile, cancellationToken)).Trim());
        dataSource = builder.Build();
    }

    internal async Task CheckReadinessAsync(CancellationToken cancellationToken)
    {
        if (dataSource is null)
        {
            return;
        }
        await using var command = dataSource.CreateCommand("SELECT id, geom FROM api_reference.reference_points LIMIT 0");
        await command.ExecuteScalarAsync(cancellationToken);
    }

    internal async Task<FeaturePage> ReadAsync(FeatureQuery query, CancellationToken cancellationToken)
    {
        if (dataSource is null)
        {
            throw new InvalidOperationException("Feature queries are disabled.");
        }
        await using var command = FeatureQuerySql.Create(dataSource, query);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var features = new List<GeoJsonFeature>();
        var vertices = new List<int>();
        var hasMore = false;
        while (await reader.ReadAsync(cancellationToken))
        {
            if (vertices.Count == query.Limit)
            {
                hasMore = true;
                break;
            }
            vertices.Add(reader.GetInt32(3));
            if (!reader.IsDBNull(4))
            {
                features.Add(new GeoJsonFeature
                {
                    Id = reader.GetGuid(0),
                    Properties = new(reader.GetString(1), reader.GetGuid(2)),
                    Geometry = JsonSerializer.Deserialize<GeoJsonGeometry>(reader.GetString(4), JsonSerializerOptions.Web)
                        ?? throw new JsonException("Missing canonical geometry.")
                });
            }
        }
        var failures = VertexValidation.Validate(vertices);
        return new FeaturePage
        {
            Features = failures.Count == 0 ? features.AsReadOnly() : [],
            NextCursor = failures.Count == 0 && hasMore ? FeatureCursor.Create(query, features[^1].Id) : null,
            Failures = failures
        };
    }

    public ValueTask DisposeAsync() => dataSource?.DisposeAsync() ?? ValueTask.CompletedTask;
}
