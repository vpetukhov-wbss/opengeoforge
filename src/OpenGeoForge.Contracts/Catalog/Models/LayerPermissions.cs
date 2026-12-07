using System.ComponentModel;

namespace OpenGeoForge.Contracts.Catalog.Models;

[Description("Effective permissions for this response. Only anonymous reference-metadata discovery is currently available.")]
public sealed record LayerPermissions
{
    public required bool Discover { get; init; }

    public required bool Query { get; init; }

    public required bool Render { get; init; }

    public required bool Edit { get; init; }
}
