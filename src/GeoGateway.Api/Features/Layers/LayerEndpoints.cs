namespace GeoGateway.Api.Features.Layers;

internal static class LayerEndpoints
{
    internal static void MapLayerEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/layers").WithGroupName("v1").WithTags("Layers")
            .AllowAnonymous().AddEndpointFilter<CatalogueQueryFilter>()
            .ProducesProblem(StatusCodes.Status500InternalServerError);
        ListLayersEndpoint.Map(group);
        GetLayerEndpoint.Map(group);
    }
}
