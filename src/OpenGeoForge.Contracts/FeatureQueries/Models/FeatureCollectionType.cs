using System.Text.Json.Serialization;

namespace OpenGeoForge.Contracts.FeatureQueries.Models;

[JsonConverter(typeof(JsonStringEnumConverter<FeatureCollectionType>))]
public enum FeatureCollectionType
{
    FeatureCollection
}
