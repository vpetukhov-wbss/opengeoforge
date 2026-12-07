using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace OpenGeoForge.Contracts.Catalog.Models;

public sealed record LayerMetadata
{
    [MinLength(1), MaxLength(64), RegularExpression("^[a-z][a-z0-9]*(?:-[a-z0-9]+)*$")]
    public required string Id { get; init; }

    public required string Title { get; init; }

    public required string Description { get; init; }

    public required LayerGeometryType GeometryType { get; init; }

    [Description("CRS of the coverage metadata: OGC:CRS84, WGS 84 longitude then latitude.")]
    public required string Crs { get; init; }

    [Description("Coordinate dimension count; the reference layers are strictly 2D with no Z or M.")]
    public required int Dimensions { get; init; }

    public required LayerBounds Bounds { get; init; }

    public required LayerDeliveryCapabilities Delivery { get; init; }

    public required LayerPermissions Permissions { get; init; }

    public required LayerAttribution Attribution { get; init; }
}
