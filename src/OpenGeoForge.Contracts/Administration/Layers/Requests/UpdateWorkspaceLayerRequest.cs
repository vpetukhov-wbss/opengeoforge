using System.Text.Json.Serialization;
using OpenGeoForge.Contracts.Administration.Layers.Models;

namespace OpenGeoForge.Contracts.Administration.Layers.Requests;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record UpdateWorkspaceLayerRequest
{
    public required Guid Version { get; init; }
    public required WorkspaceLayerSettings Settings { get; init; }
}
