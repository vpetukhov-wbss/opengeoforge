using System.Text.Json.Serialization;

namespace OpenGeoForge.Contracts.Administration.Workspaces.Models;

[JsonConverter(typeof(JsonStringEnumConverter<WorkspaceState>))]
public enum WorkspaceState : short
{
    [JsonStringEnumMemberName("active")]
    Active = 1,
    [JsonStringEnumMemberName("paused")]
    Paused = 2
}
