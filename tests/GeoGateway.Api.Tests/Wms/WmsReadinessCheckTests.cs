using System.Net;
using GeoGateway.Api.Features.Wms;
using GeoGateway.Api.Features.Wms.Configuration;
using GeoGateway.Api.Features.Wms.Readiness;
using GeoGateway.Api.Tests.Wms.Infrastructure;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace GeoGateway.Api.Tests.Wms;

public sealed class WmsReadinessCheckTests
{
    [Theory]
    [InlineData(false, HealthStatus.Healthy)]
    [InlineData(true, HealthStatus.Unhealthy)]
    public async Task Configured_renderer_requires_a_successful_probe_before_readiness(
        bool enabled, HealthStatus expected)
    {
        using var services = RendererServices(new RendererTransport((_, _) =>
            throw new InvalidOperationException("Health reads must not trigger renderer requests.")));
        var check = CreateCheck(services, enabled);

        var result = await check.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        Assert.Equal(expected, result.Status);
    }

    [Fact]
    public async Task Fixed_render_probe_detects_failure_and_recovers_without_request_credentials()
    {
        var calls = 0;
        var transport = new RendererTransport((request, _) =>
        {
            calls++;
            var uri = request.RequestUri!;
            Assert.Equal("/geoserver/reference/wms", uri.AbsolutePath);
            var query = QueryHelpers.ParseQuery(uri.Query);
            Assert.Equal("reference_points", query["LAYERS"].ToString());
            Assert.Equal("1.1.1", query["VERSION"].ToString());
            Assert.Equal("EPSG:4326", query["SRS"].ToString());
            Assert.Equal("1", query["WIDTH"].ToString());
            Assert.Equal("1", query["HEIGHT"].ToString());
            Assert.Null(request.Headers.Authorization);
            Assert.False(request.Headers.Contains("Cookie"));
            return Task.FromResult(calls == 2
                ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                : WmsFixture.Image());
        });
        using var services = RendererServices(transport);
        var check = CreateCheck(services, enabled: true);

        foreach (var expected in new[] { HealthStatus.Healthy, HealthStatus.Unhealthy, HealthStatus.Healthy })
        {
            await check.ProbeAsync(CancellationToken.None);
            var result = await check.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);
            Assert.Equal(expected, result.Status);
        }

        Assert.Equal(3, calls);
    }

    private static ServiceProvider RendererServices(RendererTransport transport)
    {
        var services = new ServiceCollection();
        services.AddHttpClient(WmsSetup.RendererClientName, client => client.BaseAddress = new Uri("https://renderer.example.invalid"))
            .ConfigurePrimaryHttpMessageHandler(() => transport);
        return services.BuildServiceProvider();
    }

    private static WmsReadinessCheck CreateCheck(ServiceProvider services, bool enabled) =>
        new(Options.Create(new WmsOptions { Enabled = enabled, ReadinessEnabled = enabled }),
            services.GetRequiredService<IHttpClientFactory>(), NullLogger<WmsReadinessCheck>.Instance);
}
