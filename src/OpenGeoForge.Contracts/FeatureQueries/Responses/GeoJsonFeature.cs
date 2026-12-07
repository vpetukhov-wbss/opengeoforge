using OpenGeoForge.Contracts.FeatureQueries.Models;

namespace OpenGeoForge.Contracts.FeatureQueries.Responses;

public sealed record GeoJsonFeature
{
    public FeatureType Type => FeatureType.Feature;
    public required Guid Id { get; init; }
    public required GeoJsonGeometry Geometry { get; init; }
    public required FeatureProperties Properties { get; init; }
}
