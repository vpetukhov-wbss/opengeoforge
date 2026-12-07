using GeoGateway.Api.Features.Catalog.Errors;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using GeoGateway.Api.Features.Catalog.Rules;
using GeoGateway.Api.Validation;
using Microsoft.AspNetCore.Http.HttpResults;
using OpenGeoForge.Contracts.Catalog.Models;

namespace GeoGateway.Api.Features.Catalog.Endpoints;

internal static class GetLayerEndpoint
{
    private static readonly ValidatingRule<string> Validation = new(new LayerIdLengthRule(), new LayerIdFormatRule());

    internal static void Map(RouteGroupBuilder group) => group.MapGet("/{layerId}", Handle)
        .WithName("GetLayer").WithSummary("Get a published reference layer")
        .WithDescription("Anonymous metadata discovery by stable public ID. No query parameters; no-store. Invalid IDs return 400; absent or unpublished layers return the same 404.")
        .ProducesProblem(StatusCodes.Status404NotFound);

    private static Results<Ok<LayerMetadata>, ValidationProblem, ProblemHttpResult> Handle(
        [Description("Stable lowercase public layer ID, for example reference-points."), MinLength(1), MaxLength(64),
         RegularExpression("^[a-z][a-z0-9]*(?:-[a-z0-9]+)*$")] string layerId,
        HttpContext context, PublishedLayerCatalog catalogue)
    {
        var failures = Validation.Validate(layerId);
        if (failures.Count != 0)
        {
            return CatalogProblems.InvalidRequest(context, "layerId", failures);
        }

        var layer = catalogue.Find(layerId);
        return layer is null ? CatalogProblems.LayerNotFound(context) : TypedResults.Ok(layer);
    }
}
