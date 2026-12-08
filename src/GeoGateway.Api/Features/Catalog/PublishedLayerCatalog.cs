using GeoGateway.Api.Features.FeatureQueries.Configuration;
using GeoGateway.Api.Features.Wms.Configuration;
using Microsoft.Extensions.Options;
using OpenGeoForge.Contracts.Catalog.Models;

namespace GeoGateway.Api.Features.Catalog;

internal sealed class PublishedLayerCatalog(IOptions<FeatureQueryOptions> options, IOptions<WmsOptions> wms)
{
    // Explicit publication decisions, not a scan of private database or GeoServer names.
    private readonly IReadOnlyList<LayerMetadata> layers = CreateLayers(queriesEnabled: options.Value.Enabled, wmsEnabled: wms.Value.Enabled);

    private static IReadOnlyList<LayerMetadata> CreateLayers(bool queriesEnabled, bool wmsEnabled)
    {
        var delivery = MetadataOnlyDelivery with { GeoJson = queriesEnabled, Wms = wmsEnabled };
        var permissions = PublicMetadataPermissions with { Query = queriesEnabled, Render = wmsEnabled };
        return Array.AsReadOnly<LayerMetadata>([
        new()
        {
            Id = ReferenceLayerIds.Points,
            Title = "Sofia verification point",
            Description = "Hand-authored synthetic point near Sofia, Bulgaria.",
            GeometryType = LayerGeometryType.Point,
            Crs = "OGC:CRS84",
            Dimensions = 2,
            Bounds = new() { West = 23.3219, South = 42.6977, East = 23.3219, North = 42.6977 },
            Delivery = delivery,
            Permissions = permissions,
            Attribution = Attribution
        },
        new()
        {
            Id = ReferenceLayerIds.Lines,
            Title = "Synthetic verification line",
            Description = "Hand-authored synthetic line; not a surveyed road.",
            GeometryType = LayerGeometryType.LineString,
            Crs = "OGC:CRS84",
            Dimensions = 2,
            Bounds = new() { West = 23.3209, South = 42.6972, East = 23.3229, North = 42.6982 },
            Delivery = delivery,
            Permissions = permissions,
            Attribution = Attribution
        },
        new()
        {
            Id = ReferenceLayerIds.Polygons,
            Title = "Synthetic verification area",
            Description = "Hand-authored synthetic area; not a parcel or ownership boundary.",
            GeometryType = LayerGeometryType.Polygon,
            Crs = "OGC:CRS84",
            Dimensions = 2,
            Bounds = new() { West = 23.3199, South = 42.6962, East = 23.3239, North = 42.6992 },
            Delivery = delivery,
            Permissions = permissions,
            Attribution = Attribution
        }
        ]);
    }

    private static LayerDeliveryCapabilities MetadataOnlyDelivery { get; } = new()
    {
        GeoJson = false,
        Wms = false,
        Wmts = false,
        Mvt = false
    };

    private static LayerPermissions PublicMetadataPermissions { get; } = new()
    {
        Discover = true,
        Query = false,
        Render = false,
        Edit = false
    };

    private static LayerAttribution Attribution { get; } = new("CC0-1.0",
        "https://github.com/vpetukhov-wbss/opengeoforge/tree/main/database/fixtures");

    internal IReadOnlyList<LayerMetadata> List() => layers;

    internal LayerMetadata? Find(string layerId) => layers.FirstOrDefault(layer => layer.Id == layerId);
}
