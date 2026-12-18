using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace OpenGeoForge.Contracts.Administration.Layers.Models;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record WorkspaceLayerSettings
{
    [MinLength(1), MaxLength(120)]
    public required string Title { get; init; }

    [MaxLength(1000)]
    public required string Description { get; init; }

    [RegularExpression("^#[0-9A-Fa-f]{6}$")]
    public required string Color { get; init; }

    [Range(0.0, 1.0)]
    public required double Opacity { get; init; }
}
