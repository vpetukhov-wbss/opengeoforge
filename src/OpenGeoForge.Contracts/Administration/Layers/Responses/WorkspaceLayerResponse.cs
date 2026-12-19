using OpenGeoForge.Contracts.Administration.Layers.Models;

namespace OpenGeoForge.Contracts.Administration.Layers.Responses;

public sealed record WorkspaceLayerResponse
{
    public required Guid WorkspaceId { get; init; }
    public required string LayerId { get; init; }
    public required WorkspaceLayerProfile Profile { get; init; }
    public required WorkspaceLayerSettings Settings { get; init; }
    public required WorkspaceLayerPublicationState State { get; init; }
    public required Guid Version { get; init; }
}
