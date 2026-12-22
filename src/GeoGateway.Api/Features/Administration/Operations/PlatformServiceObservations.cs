using GeoGateway.Api.Features.Health;
using OpenGeoForge.Contracts.Administration.Operations.Models;

namespace GeoGateway.Api.Features.Administration.Operations;

internal static class PlatformServiceObservations
{
    internal static PlatformServiceObservation Dependency(string serviceId, bool enabled,
        DependencyProbeSample? sample, TimeSpan maximumAge) => new()
    {
        ServiceId = serviceId,
        RequiredForReadiness = enabled,
        State = !enabled ? PlatformServiceState.NotConfigured
            : sample is null ? PlatformServiceState.Unknown
            : !sample.IsFresh(maximumAge) ? PlatformServiceState.Stale
            : sample.Healthy ? PlatformServiceState.Healthy : PlatformServiceState.Unhealthy,
        ObservedAt = enabled ? sample?.ObservedAt : null,
        ProbeDurationMilliseconds = enabled ? sample?.DurationMilliseconds : null
    };

    internal static PlatformServiceObservation Unobserved(string serviceId) => new()
    {
        ServiceId = serviceId,
        State = PlatformServiceState.Unknown,
        RequiredForReadiness = false
    };
}
