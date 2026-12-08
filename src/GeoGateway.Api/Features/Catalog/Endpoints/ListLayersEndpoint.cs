using GeoGateway.Api.Features.AccessControl;
using GeoGateway.Api.Features.AccessControl.Authorization;
using GeoGateway.Api.Features.Catalog.Permissions;
using Microsoft.AspNetCore.Http.HttpResults;
using OpenGeoForge.Contracts.Catalog.Models;
using OpenGeoForge.Contracts.Catalog.Responses;

namespace GeoGateway.Api.Features.Catalog.Endpoints;

internal static class ListLayersEndpoint
{
    internal static void Map(RouteGroupBuilder group) => group.MapGet("", Handle)
        .WithLayerAccess(LayerOperation.Discover)
        .WithName("ListLayers").WithSummary("List published reference layers")
        .WithDescription("Lists only layers discoverable by the caller, in stable order; permissions reflect caller scopes/grants. Explicit anonymous reference mode remains available. No query parameters; no-store.")
        .ProducesValidationProblem();

    private static async Task<Ok<LayerListResponse>> Handle(HttpContext context, PublishedLayerCatalog catalogue, CallerLayerMetadata metadata)
    {
        var visible = new List<LayerMetadata>();
        foreach (var layer in catalogue.List())
        {
            if (await metadata.ReadAsync(layer, context.User) is { } projected)
            {
                visible.Add(projected);
            }
        }
        return TypedResults.Ok(new LayerListResponse(visible.AsReadOnly()));
    }
}
