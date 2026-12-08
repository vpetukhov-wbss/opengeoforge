using GeoGateway.Api.Configuration;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using OpenGeoForge.Contracts.Health;

namespace GeoGateway.Api.Features.Health;

internal static class HealthEndpoints
{
    internal static void MapHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHealthChecks("/health/live", CreateOptions(static _ => false)).AllowAnonymous();
        endpoints.MapHealthChecks("/health/ready", CreateOptions(static check => check.Tags.Contains("ready"))).AllowAnonymous();
    }

    private static HealthCheckOptions CreateOptions(Func<HealthCheckRegistration, bool> predicate) => new()
    {
        Predicate = predicate,
        AllowCachingResponses = false,
        ResultStatusCodes =
        {
            [HealthStatus.Healthy] = StatusCodes.Status200OK,
            [HealthStatus.Degraded] = StatusCodes.Status503ServiceUnavailable,
            [HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable
        },
        ResponseWriter = static (context, report) =>
        {
            var service = context.RequestServices.GetRequiredService<IOptions<GatewayOptions>>().Value.ServiceName;

            // Deliberately omit health descriptions, exception messages and dependency data.
            return context.Response.WriteAsJsonAsync(
                new HealthResponse(service, report.Status.ToString()),
                cancellationToken: context.RequestAborted);
        }
    };
}
