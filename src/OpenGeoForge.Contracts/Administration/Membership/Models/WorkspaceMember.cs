namespace OpenGeoForge.Contracts.Administration.Membership.Models;

public sealed record WorkspaceMember
{
    public required Guid Id { get; init; }
    public required string Issuer { get; init; }
    public required string Subject { get; init; }
    public required WorkspaceMemberRole Role { get; init; }
}
