namespace OpenGeoForge.Contracts.Administration.Operations.Models;

public sealed record PlatformServiceObservation
{
    public required string ServiceId { get; init; }
    public required PlatformServiceState State { get; init; }
    public required bool RequiredForReadiness { get; init; }
    public DateTimeOffset? ObservedAt { get; init; }
    public long? ProbeDurationMilliseconds { get; init; }
}
