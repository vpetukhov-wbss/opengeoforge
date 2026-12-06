using OpenGeoForge.Contracts.Layers;

namespace GeoGateway.Api.Features.Layers;

internal sealed class PublishedLayerCatalogue
{
    // Explicit publication decisions, not a scan of private database or GeoServer names.
    private readonly IReadOnlyList<LayerMetadata> layers = Array.AsReadOnly<LayerMetadata>([
        new("reference-points", "Sofia verification point", "Hand-authored synthetic point near Sofia, Bulgaria.",
            LayerGeometryType.Point, "OGC:CRS84", 2,
            new(23.3219, 42.6977, 23.3219, 42.6977),
            new(false, false, false, false), new(true, false, false, false), Attribution),
        new("reference-lines", "Synthetic verification line", "Hand-authored synthetic line; not a surveyed road.",
            LayerGeometryType.LineString, "OGC:CRS84", 2,
            new(23.3209, 42.6972, 23.3229, 42.6982),
            new(false, false, false, false), new(true, false, false, false), Attribution),
        new("reference-polygons", "Synthetic verification area", "Hand-authored synthetic area; not a parcel or ownership boundary.",
            LayerGeometryType.Polygon, "OGC:CRS84", 2,
            new(23.3199, 42.6962, 23.3239, 42.6992),
            new(false, false, false, false), new(true, false, false, false), Attribution)
    ]);

    private static LayerAttribution Attribution { get; } = new("CC0-1.0",
        "https://github.com/vpetukhov-wbss/opengeoforge/tree/main/database/fixtures");

    internal IReadOnlyList<LayerMetadata> List() => layers;

    internal LayerMetadata? Find(string layerId) => layers.FirstOrDefault(layer => layer.Id == layerId);
}
