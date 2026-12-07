using OpenGeoForge.Contracts.FeatureQueries.Responses;

namespace GeoGateway.Api.Features.FeatureQueries.Data;

internal sealed record FeaturePage
{
    public required IReadOnlyList<GeoJsonFeature> Features { get; init; }
    public required string? NextCursor { get; init; }
    public required IReadOnlyList<string> Failures { get; init; }
}
