namespace OpenGeoForge.Contracts.Administration.Responses;

public sealed record AdminContextResponse
{
    public required bool CanReadPlatform { get; init; }
    public bool CanWritePlatform { get; init; }
    public bool CanDelegatePlatform { get; init; }
    public required IReadOnlyList<string> WorkspaceIds { get; init; }
}
