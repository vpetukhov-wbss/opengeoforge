using System.Text.Json.Serialization;

namespace OpenGeoForge.Contracts.Catalog.Models;

[JsonConverter(typeof(JsonStringEnumConverter<LayerGeometryType>))]
public enum LayerGeometryType
{
    Point,
    LineString,
    Polygon
}
