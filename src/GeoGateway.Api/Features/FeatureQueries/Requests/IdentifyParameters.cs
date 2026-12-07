using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace GeoGateway.Api.Features.FeatureQueries.Requests;

internal sealed record IdentifyParameters
{
    [FromQuery(Name = "bbox"), Required, MaxLength(160), Description("Required west,south,east,north, at most 1 degree per axis; clips the identify search.")]
    public string? Bbox { get; init; }
    [FromQuery(Name = "longitude"), Required, Range(-180, 180), Description("Required longitude in OGC:CRS84; must be inside bbox.")]
    public double? Longitude { get; init; }
    [FromQuery(Name = "latitude"), Required, Range(-90, 90), Description("Required latitude in OGC:CRS84; must be inside bbox.")]
    public double? Latitude { get; init; }
    [FromQuery(Name = "radiusMeters"), Required, Range(1, 500), Description("Required geodesic distance 1–500 metres; results are also restricted by bbox.")]
    public double? RadiusMeters { get; init; }
    [FromQuery(Name = "limit"), Range(1, 100), Description("Page size 1–100, default 20. UUID order, not nearest-first.")]
    public int? Limit { get; init; }
    [FromQuery(Name = "name"), MaxLength(200)]
    public string? Name { get; init; }
    [FromQuery(Name = "cursor"), MaxLength(104)]
    public string? Cursor { get; init; }
}
