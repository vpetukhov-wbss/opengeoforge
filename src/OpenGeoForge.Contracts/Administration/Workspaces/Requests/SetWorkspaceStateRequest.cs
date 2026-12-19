namespace OpenGeoForge.Contracts.Administration.Workspaces.Requests;

public sealed record SetWorkspaceStateRequest
{
    public required Guid Version { get; init; }
}
