namespace OpenGeoForge.Contracts.Administration.Layers.Responses;

public sealed record WorkspaceLayerListResponse
{
    public required IReadOnlyList<WorkspaceLayerResponse> Layers { get; init; }
    public string? NextCursor { get; init; }
}
