using GeoGateway.Api.Features.AccessControl;
using GeoGateway.Api.Features.AccessControl.Authorization;
using GeoGateway.Api.Features.Catalog;
using GeoGateway.Api.Features.FeatureQueries.Data;
using GeoGateway.Api.Features.FeatureQueries.Requests;
using OpenGeoForge.Contracts.FeatureQueries.Responses;

namespace GeoGateway.Api.Features.FeatureQueries.Endpoints;

internal static class ListFeaturesEndpoint
{
    internal static void Map(RouteGroupBuilder group) => group.MapGet("/features/{layerId}", HandleAsync)
        .WithLayerAccess(LayerOperation.Query)
        .WithName("ListFeatures").WithSummary("Query a bounded page of approved reference features")
        .WithDescription("Curated synthetic CC0 features; secured mode requires query scope and an exact layer grant. Required bbox, exact name filter, UUID keyset cursor; at most 100 results and 10000 page vertices. No-store. Queries require explicit database configuration.")
        .Produces<GeoJsonFeatureCollection>(contentType: "application/geo+json");

    private static Task<IResult> HandleAsync(string layerId, [AsParameters] ListFeatureParameters parameters,
        HttpContext context, PublishedLayerCatalog catalog, FeatureQueryStore store, CancellationToken cancellationToken) =>
        FeatureQueryHandler.HandleAsync(new FeatureQueryInput
        {
            LayerId = layerId,
            Operation = FeatureOperation.List,
            Parameters = context.Request.Query
        }, context, catalog, store, cancellationToken);
}
