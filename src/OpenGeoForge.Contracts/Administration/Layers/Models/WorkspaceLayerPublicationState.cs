using System.Text.Json.Serialization;

namespace OpenGeoForge.Contracts.Administration.Layers.Models;

[JsonConverter(typeof(JsonStringEnumConverter<WorkspaceLayerPublicationState>))]
public enum WorkspaceLayerPublicationState : short
{
    [JsonStringEnumMemberName("draft")]
    Draft = 1,
    [JsonStringEnumMemberName("published")]
    Published = 2
}
