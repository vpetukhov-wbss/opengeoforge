using System.ComponentModel.DataAnnotations;
using OpenGeoForge.Contracts.Administration.Membership.Models;

namespace OpenGeoForge.Contracts.Administration.Membership.Requests;

public sealed record CreateWorkspaceMemberRequest
{
    [MinLength(1), MaxLength(1024)]
    public required string Issuer { get; init; }

    [MinLength(1), MaxLength(256)]
    public required string Subject { get; init; }

    public required WorkspaceMemberRole Role { get; init; }
}
