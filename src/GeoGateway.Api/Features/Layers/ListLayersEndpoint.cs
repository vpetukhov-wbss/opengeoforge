using Microsoft.AspNetCore.Http.HttpResults;
using OpenGeoForge.Contracts.Layers;

namespace GeoGateway.Api.Features.Layers;

internal static class ListLayersEndpoint
{
    internal static void Map(RouteGroupBuilder group) => group.MapGet("", Handle)
        .WithName("ListLayers").WithSummary("List published reference layers")
        .WithDescription("Anonymous metadata discovery. Returns the three curated synthetic layers in stable order. No query parameters; no-store. Delivery and edit operations are not yet available.")
        .ProducesValidationProblem();

    private static Ok<LayerListResponse> Handle(PublishedLayerCatalogue catalogue) =>
        TypedResults.Ok(new LayerListResponse(catalogue.List()));
}
