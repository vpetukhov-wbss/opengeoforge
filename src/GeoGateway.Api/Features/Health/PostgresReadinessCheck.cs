using System.Diagnostics;
using GeoGateway.Api.Features.Administration.Audit;
using GeoGateway.Api.Features.Administration.Workspaces.Data;
using GeoGateway.Api.Features.FeatureQueries.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace GeoGateway.Api.Features.Health;

internal sealed class PostgresReadinessCheck(
    FeatureQueryStore queries,
    WorkspaceDirectoryStore directory,
    AdministrativeAuditReader audit,
    ILogger<PostgresReadinessCheck> logger) : IHealthCheck
{
    internal static readonly TimeSpan MaximumSampleAge = TimeSpan.FromSeconds(20);
    private volatile DependencyProbeSample? latest;

    internal DependencyProbeSample? LatestSample => latest;

    internal bool Enabled => queries.Enabled || directory.Enabled || audit.Enabled;

    internal async Task ProbeAsync(CancellationToken stoppingToken)
    {
        var started = Stopwatch.GetTimestamp();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(4));
        var healthy = false;
        try
        {
            await Task.WhenAll(
                queries.CheckReadinessAsync(timeout.Token),
                directory.CheckReadinessAsync(timeout.Token),
                audit.CheckReadinessAsync(timeout.Token));
            healthy = true;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }
        catch (Exception error) when (error is NpgsqlException or IOException or UnauthorizedAccessException
            or TimeoutException or OperationCanceledException)
        {
            // Dependency diagnostics (including addresses and credential errors) must not enter logs or public health.
        }

        if (latest?.Healthy != healthy)
        {
            if (healthy)
            {
                logger.LogInformation("PostgreSQL readiness probes succeeded.");
            }
            else
            {
                logger.LogWarning("A configured PostgreSQL readiness probe failed.");
            }
        }
        latest = DependencyProbeSample.Capture(healthy, started);
    }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var sample = latest;
        return Task.FromResult(!Enabled ||
            (sample is { Healthy: true } && sample.IsFresh(MaximumSampleAge))
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("PostgreSQL readiness is unavailable."));
    }
}
