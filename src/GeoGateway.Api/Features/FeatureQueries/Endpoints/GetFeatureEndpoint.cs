using GeoGateway.Api.Features.AccessControl;
using GeoGateway.Api.Features.AccessControl.Authorization;
using GeoGateway.Api.Features.Catalog;
using GeoGateway.Api.Features.FeatureQueries.Data;
using GeoGateway.Api.Features.FeatureQueries.Requests;
using OpenGeoForge.Contracts.FeatureQueries.Responses;

namespace GeoGateway.Api.Features.FeatureQueries.Endpoints;

internal static class GetFeatureEndpoint
{
    internal static void Map(RouteGroupBuilder group) => group.MapGet("/features/{layerId}/{featureId}", HandleAsync)
        .WithLayerAccess(LayerOperation.Query)
        .WithName("GetFeature").WithSummary("Get one approved reference feature by stable UUID")
        .WithDescription("Curated synthetic CC0 feature; secured mode requires query scope and an exact layer grant. No query parameters. At most 10000 vertices; no-store.")
        .Produces<GeoJsonFeature>(contentType: "application/geo+json");

    private static Task<IResult> HandleAsync(string layerId, string featureId,
        HttpContext context, PublishedLayerCatalog catalog, FeatureQueryStore store, CancellationToken cancellationToken) =>
        FeatureQueryHandler.HandleAsync(new FeatureQueryInput
        {
            LayerId = layerId,
            FeatureId = featureId,
            Operation = FeatureOperation.Detail,
            Parameters = context.Request.Query
        }, context, catalog, store, cancellationToken);
}
