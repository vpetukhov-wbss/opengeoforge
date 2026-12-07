using System.ComponentModel.DataAnnotations;

namespace OpenGeoForge.Contracts.FeatureQueries.Models;

public sealed record PointGeometry : GeoJsonGeometry
{
    [MinLength(2), MaxLength(2)]
    public required double[] Coordinates { get; init; }
}
