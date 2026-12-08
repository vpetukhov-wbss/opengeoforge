using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using GeoGateway.Api.Features.AccessControl;
using GeoGateway.Api.Features.AccessControl.Authorization;
using GeoGateway.Api.Features.AccessControl.Http;
using GeoGateway.Api.Features.Catalog.Errors;
using GeoGateway.Api.Features.Catalog.Permissions;
using GeoGateway.Api.Features.Catalog.Rules;
using GeoGateway.Api.Validation;
using Microsoft.AspNetCore.Http.HttpResults;
using OpenGeoForge.Contracts.Catalog.Models;

namespace GeoGateway.Api.Features.Catalog.Endpoints;

internal static class GetLayerEndpoint
{
    private static readonly ValidatingRule<string> Validation = new(new LayerIdLengthRule(), new LayerIdFormatRule());

    internal static void Map(RouteGroupBuilder group) => group.MapGet("/{layerId}", Handle)
        .WithLayerAccess(LayerOperation.Discover)
        .WithName("GetLayer").WithSummary("Get a published reference layer")
        .WithDescription("Metadata discovery by stable public ID requires the caller's discovery scope and exact layer grant in secured mode. No query parameters; no-store. After authorization, invalid IDs return 400 and absent/unpublished layers return the same 404.")
        .ProducesProblem(StatusCodes.Status404NotFound);

    private static async Task<Results<Ok<LayerMetadata>, ValidationProblem, ProblemHttpResult>> Handle(
        [Description("Stable lowercase public layer ID, for example reference-points."), MinLength(1), MaxLength(64),
         RegularExpression("^[a-z][a-z0-9]*(?:-[a-z0-9]+)*$")] string layerId,
        HttpContext context, PublishedLayerCatalog catalogue, CallerLayerMetadata metadata)
    {
        var failures = Validation.Validate(layerId);
        if (failures.Count != 0)
        {
            return CatalogProblems.InvalidRequest(context, "layerId", failures);
        }

        var layer = catalogue.Find(layerId);
        if (layer is null) return CatalogProblems.LayerNotFound(context);
        var projected = await metadata.ReadAsync(layer, context.User);
        return projected is null ? AccessProblems.Create(context, StatusCodes.Status403Forbidden, "access-denied") : TypedResults.Ok(projected);
    }
}
