using System.Text.Json.Serialization;

namespace OpenGeoForge.Contracts.Administration.Layers.Requests;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ChangeWorkspaceLayerPublicationRequest
{
    public required Guid Version { get; init; }
}
