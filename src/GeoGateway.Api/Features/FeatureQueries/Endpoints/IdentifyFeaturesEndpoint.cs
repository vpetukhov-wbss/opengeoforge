using GeoGateway.Api.Features.AccessControl;
using GeoGateway.Api.Features.AccessControl.Authorization;
using GeoGateway.Api.Features.Catalog;
using GeoGateway.Api.Features.FeatureQueries.Data;
using GeoGateway.Api.Features.FeatureQueries.Requests;
using OpenGeoForge.Contracts.FeatureQueries.Responses;

namespace GeoGateway.Api.Features.FeatureQueries.Endpoints;

internal static class IdentifyFeaturesEndpoint
{
    internal static void Map(RouteGroupBuilder group) => group.MapGet("/identify/{layerId}", HandleAsync)
        .WithLayerAccess(LayerOperation.Query)
        .WithName("IdentifyFeatures").WithSummary("Identify features within a bounded geodesic distance")
        .WithDescription("Curated synthetic CC0 features; secured mode requires query scope and an exact layer grant. Required bbox clips search; longitude, latitude and radiusMeters 1–500 required. UUID keyset order, not nearest-first. Same page/vertex/time budgets as list; no-store.")
        .Produces<GeoJsonFeatureCollection>(contentType: "application/geo+json");

    private static Task<IResult> HandleAsync(string layerId, [AsParameters] IdentifyParameters parameters,
        HttpContext context, PublishedLayerCatalog catalog, FeatureQueryStore store, CancellationToken cancellationToken) =>
        FeatureQueryHandler.HandleAsync(new FeatureQueryInput
        {
            LayerId = layerId,
            Operation = FeatureOperation.Identify,
            Parameters = context.Request.Query
        }, context, catalog, store, cancellationToken);
}
