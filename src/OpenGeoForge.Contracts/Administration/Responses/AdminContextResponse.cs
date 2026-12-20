using OpenGeoForge.Contracts.Catalog.Models;

namespace OpenGeoForge.Contracts.Administration.Responses;

public sealed record AdminContextResponse
{
    public required bool CanReadPlatform { get; init; }
    public bool CanWritePlatform { get; init; }
    public bool CanDelegatePlatform { get; init; }
    public required IReadOnlyList<string> WorkspaceIds { get; init; }
    public IReadOnlyDictionary<string, string> WorkspaceNames { get; init; } = new Dictionary<string, string>();
    public bool CanWriteWorkspace { get; init; }
    public LayerPermissions? PlatformGrantScopes { get; init; }
}
