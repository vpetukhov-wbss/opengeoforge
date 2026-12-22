using OpenGeoForge.Contracts.Administration.Operations.Models;

namespace OpenGeoForge.Contracts.Administration.Operations.Responses;

public sealed record PlatformServicesResponse
{
    public required DateTimeOffset CollectedAt { get; init; }
    public required IReadOnlyList<PlatformServiceObservation> Services { get; init; }
}
