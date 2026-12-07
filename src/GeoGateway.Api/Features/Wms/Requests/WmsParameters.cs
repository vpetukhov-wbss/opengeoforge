using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace GeoGateway.Api.Features.Wms.Requests;

internal sealed record WmsParameters
{
    [FromQuery(Name = "SERVICE"), Required, Description("WMS only.")]
    public string? Service { get; init; }
    [FromQuery(Name = "REQUEST"), Required, Description("GetMap only; other OGC/admin operations are not proxied.")]
    public string? Request { get; init; }
    [FromQuery(Name = "VERSION"), Required, Description("1.1.1 or 1.3.0.")]
    public string? Version { get; init; }
    [FromQuery(Name = "LAYERS"), Required, MaxLength(64), Description("Exactly one public reference layer ID; requires its exact grant and ogf.maps.read in secured mode.")]
    public string? Layers { get; init; }
    [FromQuery(Name = "STYLES"), MaxLength(64), Description("Empty/default or the same public layer ID; no external styles.")]
    public string? Styles { get; init; }
    [FromQuery(Name = "FORMAT"), Required, Description("image/png only.")]
    public string? Format { get; init; }
    [FromQuery(Name = "SRS"), Description("EPSG:4326 or EPSG:3857; required only for WMS 1.1.1.")]
    public string? Srs { get; init; }
    [FromQuery(Name = "CRS"), Description("EPSG:4326 or EPSG:3857; required only for WMS 1.3.0.")]
    public string? Crs { get; init; }
    [FromQuery(Name = "BBOX"), Required, MaxLength(160), Description("1.1.1: x/y. 1.3.0 EPSG:4326: latitude/longitude; 3857: x/y metres. Maximum span 1 degree or 100000 metres per axis; no antimeridian wrap.")]
    public string? Bbox { get; init; }
    [FromQuery(Name = "WIDTH"), Required, Range(1, 2048), Description("1–2048; total image budget 1048576 pixels.")]
    public int? Width { get; init; }
    [FromQuery(Name = "HEIGHT"), Required, Range(1, 2048)]
    public int? Height { get; init; }
    [FromQuery(Name = "TRANSPARENT"), Description("true or false; default true.")]
    public string? Transparent { get; init; }
}
