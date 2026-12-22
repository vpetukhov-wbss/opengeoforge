using System.Diagnostics;
using GeoGateway.Api.Features.Administration.Operations;
using GeoGateway.Api.Features.Health;
using OpenGeoForge.Contracts.Administration.Operations.Models;
using Xunit;

namespace GeoGateway.Api.Tests.Administration.Operations;

public sealed class PlatformServiceObservationsTests
{
    [Theory]
    [InlineData(true, false, PlatformServiceState.Healthy)]
    [InlineData(false, false, PlatformServiceState.Unhealthy)]
    [InlineData(true, true, PlatformServiceState.Stale)]
    [InlineData(false, true, PlatformServiceState.Stale)]
    public void Freshness_is_independent_of_the_last_result(bool healthy, bool stale, PlatformServiceState expected)
    {
        var sample = new DependencyProbeSample
        {
            Healthy = healthy,
            Timestamp = Stopwatch.GetTimestamp() - (stale ? Stopwatch.Frequency * 120 : 0),
            ObservedAt = DateTimeOffset.UtcNow,
            DurationMilliseconds = 21
        };

        var observation = PlatformServiceObservations.Dependency("postgres", true, sample, TimeSpan.FromSeconds(20));

        Assert.Equal(expected, observation.State);
        Assert.Equal(sample.ObservedAt, observation.ObservedAt);
        Assert.Equal(sample.DurationMilliseconds, observation.ProbeDurationMilliseconds);
        Assert.True(observation.RequiredForReadiness);
    }

    [Theory]
    [InlineData(true, PlatformServiceState.Unknown)]
    [InlineData(false, PlatformServiceState.NotConfigured)]
    public void No_observation_is_not_a_healthy_dependency(bool enabled, PlatformServiceState expected)
    {
        var observation = PlatformServiceObservations.Dependency("postgres", enabled, null, TimeSpan.FromSeconds(20));
        Assert.Equal(expected, observation.State);
        Assert.Equal(enabled, observation.RequiredForReadiness);
        Assert.Null(observation.ObservedAt);
        Assert.Null(observation.ProbeDurationMilliseconds);
    }
}
