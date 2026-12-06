using System.Text.Json.Serialization;

namespace OpenGeoForge.Contracts.Layers;

[JsonConverter(typeof(JsonStringEnumConverter<LayerGeometryType>))]
public enum LayerGeometryType
{
    Point,
    LineString,
    Polygon
}
