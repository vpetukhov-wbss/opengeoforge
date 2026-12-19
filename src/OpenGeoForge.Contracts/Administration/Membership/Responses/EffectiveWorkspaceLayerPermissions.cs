using OpenGeoForge.Contracts.Catalog.Models;

namespace OpenGeoForge.Contracts.Administration.Membership.Responses;

public sealed record EffectiveWorkspaceLayerPermissions
{
    public required Guid WorkspaceId { get; init; }
    public required LayerPermissions Permissions { get; init; }
}
