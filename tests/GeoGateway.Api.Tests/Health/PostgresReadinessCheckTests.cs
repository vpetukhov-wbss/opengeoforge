using GeoGateway.Api.Features.Administration.Audit;
using GeoGateway.Api.Features.Administration.Workspaces.Configuration;
using GeoGateway.Api.Features.Administration.Workspaces.Data;
using GeoGateway.Api.Features.FeatureQueries.Configuration;
using GeoGateway.Api.Features.FeatureQueries.Data;
using GeoGateway.Api.Features.Health;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace GeoGateway.Api.Tests.Health;

public sealed class PostgresReadinessCheckTests
{
    [Theory]
    [InlineData(false, HealthStatus.Healthy)]
    [InlineData(true, HealthStatus.Unhealthy)]
    public async Task Configured_database_requires_a_successful_probe_before_readiness(
        bool enabled, HealthStatus expected)
    {
        await using var queries = new FeatureQueryStore(Options.Create(new FeatureQueryOptions
        {
            Enabled = enabled,
            Host = "localhost"
        }));
        var directoryOptions = Options.Create(new WorkspaceDirectoryOptions());
        await using var directory = new WorkspaceDirectoryStore(directoryOptions);
        await using var audit = new AdministrativeAuditReader(directoryOptions);
        var check = new PostgresReadinessCheck(queries, directory, audit,
            NullLogger<PostgresReadinessCheck>.Instance);

        var result = await check.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        Assert.Equal(expected, result.Status);
    }
}
