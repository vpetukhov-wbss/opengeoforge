using OpenGeoForge.Contracts.Catalog.Models;

namespace OpenGeoForge.Contracts.Catalog.Responses;

public sealed record LayerListResponse(IReadOnlyList<LayerMetadata> Layers);
