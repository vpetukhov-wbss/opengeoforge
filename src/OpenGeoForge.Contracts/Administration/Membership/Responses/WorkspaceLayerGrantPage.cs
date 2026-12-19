using OpenGeoForge.Contracts.Administration.Membership.Models;

namespace OpenGeoForge.Contracts.Administration.Membership.Responses;

public sealed record WorkspaceLayerGrantPage
{
    public required IReadOnlyList<WorkspaceLayerGrant> Grants { get; init; }
    public Guid? NextCursor { get; init; }
}
