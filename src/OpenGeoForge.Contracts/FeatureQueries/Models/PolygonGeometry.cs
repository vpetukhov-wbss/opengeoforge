using System.ComponentModel.DataAnnotations;

namespace OpenGeoForge.Contracts.FeatureQueries.Models;

public sealed record PolygonGeometry : GeoJsonGeometry
{
    [MinLength(1)]
    public required double[][][] Coordinates { get; init; }
}
