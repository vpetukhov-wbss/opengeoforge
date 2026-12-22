using System.Diagnostics;

namespace GeoGateway.Api.Features.Health;

internal sealed record DependencyProbeSample
{
    internal required bool Healthy { get; init; }
    internal required long Timestamp { get; init; }
    internal required DateTimeOffset ObservedAt { get; init; }
    internal required long DurationMilliseconds { get; init; }

    internal static DependencyProbeSample Capture(bool healthy, long started)
    {
        var completed = Stopwatch.GetTimestamp();
        return new()
        {
            Healthy = healthy,
            Timestamp = completed,
            ObservedAt = DateTimeOffset.UtcNow,
            DurationMilliseconds = (long)Stopwatch.GetElapsedTime(started, completed).TotalMilliseconds
        };
    }

    internal bool IsFresh(TimeSpan maximumAge) => Stopwatch.GetElapsedTime(Timestamp) <= maximumAge;
}
