using OpenGeoForge.Contracts.Administration.Membership.Models;

namespace OpenGeoForge.Contracts.Administration.Membership.Responses;

public sealed record WorkspaceMemberPage
{
    public required IReadOnlyList<WorkspaceMember> Members { get; init; }
    public Guid? NextCursor { get; init; }
}
