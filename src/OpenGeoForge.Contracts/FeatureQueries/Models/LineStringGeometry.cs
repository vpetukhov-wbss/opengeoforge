using System.ComponentModel.DataAnnotations;

namespace OpenGeoForge.Contracts.FeatureQueries.Models;

public sealed record LineStringGeometry : GeoJsonGeometry
{
    [MinLength(2)]
    public required double[][] Coordinates { get; init; }
}
