using System.ComponentModel;
using System.Text.Json.Serialization;
using OpenGeoForge.Contracts.Catalog.Models;

namespace OpenGeoForge.Contracts.Administration.Layers.Models;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record WorkspaceLayerProfile
{
    public required LayerGeometryType GeometryType { get; init; }

    [Description("Declared source CRS. Accepts EPSG:4326 or EPSG:3857.")]
    public required string SourceCrs { get; init; }

    public required LayerBounds Bounds { get; init; }
    public required LayerAttribution Attribution { get; init; }
}
