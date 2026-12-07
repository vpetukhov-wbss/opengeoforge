using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace OpenGeoForge.Contracts.Catalog.Models;

[Description("Coverage envelope in OGC:CRS84 longitude/latitude degrees; point envelopes may have zero area.")]
public readonly record struct LayerBounds
{
    [Range(-180, 180)]
    public required double West { get; init; }

    [Range(-90, 90)]
    public required double South { get; init; }

    [Range(-180, 180)]
    public required double East { get; init; }

    [Range(-90, 90)]
    public required double North { get; init; }
}
