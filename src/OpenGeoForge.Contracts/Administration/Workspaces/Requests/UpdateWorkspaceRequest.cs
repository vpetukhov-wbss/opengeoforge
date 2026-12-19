using OpenGeoForge.Contracts.Administration.Workspaces.Models;

namespace OpenGeoForge.Contracts.Administration.Workspaces.Requests;

public sealed record UpdateWorkspaceRequest
{
    public required WorkspaceMetadata Metadata { get; init; }
    public required Guid Version { get; init; }
}
