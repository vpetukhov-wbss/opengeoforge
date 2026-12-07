namespace OpenGeoForge.Contracts.Layers;

public sealed record LayerListResponse(IReadOnlyList<LayerMetadata> Layers);
