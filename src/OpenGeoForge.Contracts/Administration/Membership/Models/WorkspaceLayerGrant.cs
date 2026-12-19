using OpenGeoForge.Contracts.Catalog.Models;

namespace OpenGeoForge.Contracts.Administration.Membership.Models;

public sealed record WorkspaceLayerGrant
{
    public required Guid MemberId { get; init; }
    public required LayerPermissions Permissions { get; init; }
}
