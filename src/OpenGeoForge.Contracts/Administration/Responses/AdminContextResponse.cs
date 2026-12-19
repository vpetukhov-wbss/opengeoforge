namespace OpenGeoForge.Contracts.Administration.Responses;

public sealed record AdminContextResponse
{
    public required bool CanReadPlatform { get; init; }
    public required IReadOnlyList<string> WorkspaceIds { get; init; }
}
