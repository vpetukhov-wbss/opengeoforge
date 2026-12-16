using OpenGeoForge.Contracts.Administration.Workspaces.Models;

namespace OpenGeoForge.Contracts.Administration.Workspaces.Responses;

public sealed record WorkspaceResponse
{
    public required Guid Id { get; init; }
    public required WorkspaceMetadata Metadata { get; init; }
    public required WorkspaceState State { get; init; }
    public required Guid Version { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public required DateTimeOffset UpdatedAt { get; init; }
}
