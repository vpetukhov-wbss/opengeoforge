namespace OpenGeoForge.Contracts.Administration.Workspaces.Responses;

public sealed record WorkspaceListResponse
{
    public required IReadOnlyList<WorkspaceResponse> Workspaces { get; init; }
    public Guid? NextCursor { get; init; }
}
