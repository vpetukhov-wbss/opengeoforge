using GeoGateway.Api.Features.Catalog;

namespace GeoGateway.Api.Features.Wms.Publication;

internal static class ReferenceWmsLayers
{
    private static readonly WmsLayer[] Layers = [
        new(ReferenceLayerIds.Points, "reference_points"),
        new(ReferenceLayerIds.Lines, "reference_lines"),
        new(ReferenceLayerIds.Polygons, "reference_polygons")];

    internal static WmsLayer? Find(string? id) => Layers.FirstOrDefault(layer => layer.Id == id);
}
