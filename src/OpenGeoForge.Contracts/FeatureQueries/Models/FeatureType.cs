using System.Text.Json.Serialization;

namespace OpenGeoForge.Contracts.FeatureQueries.Models;

[JsonConverter(typeof(JsonStringEnumConverter<FeatureType>))]
public enum FeatureType
{
    Feature
}
