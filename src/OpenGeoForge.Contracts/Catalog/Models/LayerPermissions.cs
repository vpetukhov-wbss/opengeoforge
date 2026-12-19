using System.ComponentModel;

namespace OpenGeoForge.Contracts.Catalog.Models;

[Description("Explicit discovery, query, rendering and edit permissions for a layer.")]
public sealed record LayerPermissions
{
    public required bool Discover { get; init; }

    public required bool Query { get; init; }

    public required bool Render { get; init; }

    public required bool Edit { get; init; }
}
