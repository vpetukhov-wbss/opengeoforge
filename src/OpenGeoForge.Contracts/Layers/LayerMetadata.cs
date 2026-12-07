using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace OpenGeoForge.Contracts.Layers;

public sealed record LayerMetadata(
    [property: MinLength(1), MaxLength(64), RegularExpression("^[a-z][a-z0-9]*(?:-[a-z0-9]+)*$")]
    string Id,
    string Title,
    string Description,
    LayerGeometryType GeometryType,
    [property: Description("CRS of the coverage metadata: OGC:CRS84, WGS 84 longitude then latitude.")]
    string Crs,
    [property: Description("Coordinate dimension count; the reference layers are strictly 2D with no Z or M.")]
    int Dimensions,
    LayerBounds Bounds,
    LayerDeliveryCapabilities Delivery,
    LayerPermissions Permissions,
    LayerAttribution Attribution);
