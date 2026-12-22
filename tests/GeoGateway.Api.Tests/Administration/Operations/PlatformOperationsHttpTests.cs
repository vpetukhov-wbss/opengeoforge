using System.Net;
using System.Net.Http.Json;
using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Tests.AccessControl.Infrastructure;
using GeoGateway.Api.Tests.Administration.Workspaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using OpenGeoForge.Contracts.Administration.Operations.Models;
using OpenGeoForge.Contracts.Administration.Operations.Responses;
using Xunit;

namespace GeoGateway.Api.Tests.Administration.Operations;

public sealed class PlatformOperationsHttpTests(TestTokenIssuer issuer, WebApplicationFactory<Program> application)
    : IClassFixture<TestTokenIssuer>, IClassFixture<WebApplicationFactory<Program>>
{
    private const string Services = "/api/v1/admin/services";
    private const string Limits = "/api/v1/admin/limits";
    private readonly WorkspaceTestHost fixture = new(issuer, application);

    [Theory]
    [InlineData(Services)]
    [InlineData(Limits)]
    public async Task Only_platform_read_in_the_deployment_can_read_operational_data(string path)
    {
        await using var host = fixture.Secured();
        using var client = host.CreateClient();
        using var anonymous = await client.GetAsync(path, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        foreach (var scope in new[] { WorkspaceTestHost.PlatformWrite, WorkspaceTestHost.WorkspaceRead, "ogf.admin.platform.read.more" })
        {
            fixture.Authorize(client, new TokenRequest { Scope = scope });
            using var denied = await client.GetAsync(path, CancellationToken.None);
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            Assert.True(denied.Headers.CacheControl?.NoStore);
        }

        fixture.Authorize(client, new TokenRequest { Scope = WorkspaceTestHost.PlatformRead, Tenant = "tenant-b" });
        using var wrongTenant = await client.GetAsync(path, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Forbidden, wrongTenant.StatusCode);
        Assert.True(wrongTenant.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Services_report_process_liveness_and_missing_telemetry_explicitly()
    {
        await using var host = fixture.Secured();
        using var client = host.CreateClient();
        fixture.Authorize(client, new TokenRequest { Scope = WorkspaceTestHost.PlatformRead });
        using var response = await client.GetAsync(Services, CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var report = await response.Content.ReadFromJsonAsync<PlatformServicesResponse>(CancellationToken.None);
        Assert.NotNull(report);
        Assert.Equal(["gateway", "postgres", "geoserver", "geowebcache", "redis"], report.Services.Select(service => service.ServiceId));
        Assert.Equal(PlatformServiceState.Healthy, report.Services[0].State);
        Assert.NotNull(report.Services[0].ObservedAt);
        Assert.Equal(PlatformServiceState.NotConfigured, report.Services[1].State);
        Assert.Equal(PlatformServiceState.NotConfigured, report.Services[2].State);
        Assert.Equal(PlatformServiceState.Unknown, report.Services[3].State);
        Assert.Equal(PlatformServiceState.Unknown, report.Services[4].State);
        Assert.All(report.Services.Skip(1), service =>
        {
            Assert.Null(service.ObservedAt);
            Assert.Null(service.ProbeDurationMilliseconds);
            Assert.False(service.RequiredForReadiness);
        });
    }

    [Fact]
    public async Task Limits_report_configured_values_not_hardcoded_defaults_and_are_not_mutable()
    {
        await using var secured = fixture.Secured();
        await using var host = secured.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.Configure<AccessLimitsOptions>(options =>
            {
                options.RequestsPerMinute = 90;
                options.GlobalRequestsPerMinute = 500;
            })));
        using var client = host.CreateClient();
        fixture.Authorize(client, new TokenRequest { Scope = WorkspaceTestHost.PlatformRead });
        using var response = await client.GetAsync(Limits, CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var limits = await response.Content.ReadFromJsonAsync<PlatformLimitsResponse>(CancellationToken.None);
        Assert.NotNull(limits);
        Assert.Equal(90, limits.RequestsPerMinute);
        Assert.Equal(500, limits.GlobalRequestsPerMinute);
        Assert.Null(limits.WmsRenderTimeoutSeconds);

        fixture.Authorize(client, new TokenRequest { Scope = WorkspaceTestHost.PlatformWrite });
        using var mutation = await client.PutAsJsonAsync(Limits, new { requestsPerMinute = 1000 }, CancellationToken.None);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, mutation.StatusCode);
    }
}
