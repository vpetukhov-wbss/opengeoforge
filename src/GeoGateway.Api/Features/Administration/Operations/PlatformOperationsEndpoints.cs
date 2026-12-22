using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Features.Health;
using GeoGateway.Api.Features.Wms.Configuration;
using GeoGateway.Api.Features.Wms.Readiness;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using OpenGeoForge.Contracts.Administration.Operations.Models;
using OpenGeoForge.Contracts.Administration.Operations.Responses;

namespace GeoGateway.Api.Features.Administration.Operations;

internal static class PlatformOperationsEndpoints
{
    internal static void MapPlatformOperations(this RouteGroupBuilder group)
    {
        group.MapGet("/services", ReadServices)
            .WithName("ListPlatformServices").WithSummary("Read observed service status")
            .WithDescription("Platform read scope required. Instance-local probe observations; unknown and stale states are explicit. No-store.")
            .RequireAuthorization(PlatformAdminAccess.ReadScope).DescribeAdministrativeAccess();
        group.MapGet("/limits", ReadLimits)
            .WithName("GetPlatformLimits").WithSummary("Read configured Gateway admission limits")
            .WithDescription("Platform read scope required. Per-instance configured ceilings, not current utilization. No-store.")
            .RequireAuthorization(PlatformAdminAccess.ReadScope).DescribeAdministrativeAccess();
    }

    private static Ok<PlatformServicesResponse> ReadServices(HttpContext context, PostgresReadinessCheck postgres, WmsReadinessCheck wms)
    {
        context.Response.Headers.CacheControl = "no-store";
        var now = DateTimeOffset.UtcNow;
        PlatformServiceObservation[] services =
        [
            new()
            {
                ServiceId = "gateway",
                State = PlatformServiceState.Healthy,
                RequiredForReadiness = true,
                ObservedAt = now
            },
            PlatformServiceObservations.Dependency("postgres", postgres.Enabled, postgres.LatestSample, PostgresReadinessCheck.MaximumSampleAge),
            PlatformServiceObservations.Dependency("geoserver", wms.Enabled, wms.LatestSample, WmsReadinessCheck.MaximumSampleAge),
            PlatformServiceObservations.Unobserved("geowebcache"),
            PlatformServiceObservations.Unobserved("redis")
        ];
        return TypedResults.Ok(new PlatformServicesResponse
        {
            CollectedAt = DateTimeOffset.UtcNow,
            Services = services
        });
    }

    private static Ok<PlatformLimitsResponse> ReadLimits(HttpContext context, IOptions<AccessLimitsOptions> admission, IOptions<WmsOptions> renderer)
    {
        context.Response.Headers.CacheControl = "no-store";
        var limits = admission.Value;
        var wms = renderer.Value;
        return TypedResults.Ok(new PlatformLimitsResponse
        {
            RequestsPerMinute = limits.RequestsPerMinute,
            GlobalRequestsPerMinute = limits.GlobalRequestsPerMinute,
            ConcurrentRequests = limits.ConcurrentRequests,
            ConcurrentQueries = limits.ConcurrentQueries,
            ConcurrentQueriesPerCaller = limits.ConcurrentQueriesPerCaller,
            RequestTimeoutSeconds = limits.RequestTimeoutSeconds,
            WmsRenderTimeoutSeconds = wms.Enabled ? wms.RenderTimeoutSeconds : null
        });
    }
}
