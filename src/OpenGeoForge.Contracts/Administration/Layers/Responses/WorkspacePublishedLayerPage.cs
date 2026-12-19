using OpenGeoForge.Contracts.Catalog.Models;

namespace OpenGeoForge.Contracts.Administration.Layers.Responses;

public sealed record WorkspacePublishedLayerPage
{
    public required IReadOnlyList<LayerMetadata> Layers { get; init; }
    public string? NextCursor { get; init; }
}
