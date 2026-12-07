using OpenGeoForge.Contracts.FeatureQueries.Models;

namespace OpenGeoForge.Contracts.FeatureQueries.Responses;

public sealed record GeoJsonFeatureCollection
{
    public FeatureCollectionType Type => FeatureCollectionType.FeatureCollection;
    public required IReadOnlyList<GeoJsonFeature> Features { get; init; }
    // RFC 7946 foreign member. Null means the bounded page has no continuation.
    public required string? NextCursor { get; init; }
}
