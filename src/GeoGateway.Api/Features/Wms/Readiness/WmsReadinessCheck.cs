using System.Diagnostics;
using GeoGateway.Api.Features.Catalog;
using GeoGateway.Api.Features.Health;
using GeoGateway.Api.Features.Wms.Configuration;
using GeoGateway.Api.Features.Wms.Publication;
using GeoGateway.Api.Features.Wms.Rendering;
using GeoGateway.Api.Features.Wms.Requests;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace GeoGateway.Api.Features.Wms.Readiness;

internal sealed class WmsReadinessCheck(
    IOptions<WmsOptions> options,
    IHttpClientFactory clients,
    ILogger<WmsReadinessCheck> logger) : IHealthCheck
{
    internal static readonly TimeSpan MaximumSampleAge = TimeSpan.FromSeconds(45);

    private static readonly WmsMapRequest ProbeRequest = new()
    {
        Version = "1.1.1",
        Layer = ReferenceWmsLayers.Find(ReferenceLayerIds.Points)
            ?? throw new InvalidOperationException("The WMS reference points layer is missing."),
        Crs = "EPSG:4326",
        Bounds = new WmsBounds
        {
            FirstMinimum = 23.3179,
            SecondMinimum = 42.6937,
            FirstMaximum = 23.3259,
            SecondMaximum = 42.7017
        },
        Width = 1,
        Height = 1,
        Transparent = true
    };

    private volatile DependencyProbeSample? latest;

    internal DependencyProbeSample? LatestSample => latest;

    internal bool Enabled => options.Value.ReadinessEnabled;

    internal async Task ProbeAsync(CancellationToken stoppingToken)
    {
        var started = Stopwatch.GetTimestamp();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.RenderTimeoutSeconds));
        var healthy = false;
        try
        {
            using var client = clients.CreateClient(WmsSetup.RendererClientName);
            await new WmsRenderer(client).RenderAsync(ProbeRequest, timeout.Token);
            healthy = true;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }
        catch (Exception error) when (error is HttpRequestException or IOException or WmsUpstreamException
            or TimeoutException or OperationCanceledException)
        {
            // Dependency errors are not part of the public health contract.
        }

        if (latest?.Healthy != healthy)
        {
            if (healthy)
            {
                logger.LogInformation("The WMS readiness probe succeeded.");
            }
            else
            {
                logger.LogWarning("The WMS readiness probe failed.");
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
            : HealthCheckResult.Unhealthy("WMS readiness is unavailable."));
    }
}
