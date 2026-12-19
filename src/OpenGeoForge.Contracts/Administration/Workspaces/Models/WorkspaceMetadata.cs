using System.ComponentModel.DataAnnotations;

namespace OpenGeoForge.Contracts.Administration.Workspaces.Models;

public sealed record WorkspaceMetadata
{
    internal const int MaximumSlugLength = 64;
    public const int MaximumDisplayNameLength = 120;
    public const int MaximumDescriptionLength = 1000;

    [MinLength(1), MaxLength(MaximumSlugLength), RegularExpression("^[a-z0-9]+(?:-[a-z0-9]+)*$")]
    public required string Slug { get; init; }

    [MinLength(1), MaxLength(MaximumDisplayNameLength)]
    public required string DisplayName { get; init; }

    [MaxLength(MaximumDescriptionLength)]
    public string? Description { get; init; }
}
