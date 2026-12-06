using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace OpenGeoForge.Contracts.Layers;

[Description("Coverage envelope in OGC:CRS84 longitude/latitude degrees; point envelopes may have zero area.")]
public sealed record LayerBounds(
    [property: Range(-180, 180)] double West,
    [property: Range(-90, 90)] double South,
    [property: Range(-180, 180)] double East,
    [property: Range(-90, 90)] double North);
