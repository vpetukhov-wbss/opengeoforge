using GeoGateway.Api.Features.Catalog.Endpoints;
using GeoGateway.Api.Features.Catalog.Filters;

namespace GeoGateway.Api.Features.Catalog;

internal static class CatalogEndpoints
{
    internal static void MapCatalogEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/layers").WithGroupName("v1").WithTags("Layers")
            .AllowAnonymous().AddEndpointFilter<CatalogQueryFilter>()
            .ProducesProblem(StatusCodes.Status500InternalServerError);
        ListLayersEndpoint.Map(group);
        GetLayerEndpoint.Map(group);
    }
}
