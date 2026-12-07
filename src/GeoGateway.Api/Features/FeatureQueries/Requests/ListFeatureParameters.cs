using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace GeoGateway.Api.Features.FeatureQueries.Requests;

internal sealed record ListFeatureParameters
{
    [FromQuery(Name = "bbox"), Required, Description("Required west,south,east,north in OGC:CRS84; each span at most 1 degree."), MaxLength(160)]
    public string? Bbox { get; init; }
    [FromQuery(Name = "limit"), Range(1, 100), Description("Page size 1–100, default 20. UUID keyset order.")]
    public int? Limit { get; init; }
    [FromQuery(Name = "name"), MaxLength(200), Description("Optional exact, case-sensitive feature name; no expression language.")]
    public string? Name { get; init; }
    [FromQuery(Name = "cursor"), MaxLength(104), Description("Continuation returned by this exact query; not an authorization token or snapshot.")]
    public string? Cursor { get; init; }
}
