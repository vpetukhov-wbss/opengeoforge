using Microsoft.AspNetCore.Http.HttpResults;

namespace GeoGateway.Api.Features.Layers;

internal static class CatalogueProblems
{
    internal static ValidationProblem InvalidRequest(HttpContext context, string field, IReadOnlyList<string> failures) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = failures.ToArray() },
            type: "urn:opengeoforge:problem:invalid-request", title: "Invalid catalogue request",
            instance: context.Request.Path,
            extensions: new Dictionary<string, object?> { ["traceId"] = context.TraceIdentifier });

    internal static ProblemHttpResult LayerNotFound(HttpContext context) => TypedResults.Problem(
        statusCode: StatusCodes.Status404NotFound, type: "urn:opengeoforge:problem:layer-not-found",
        title: "Layer not found", detail: "The requested layer is not available.", instance: context.Request.Path,
        extensions: new Dictionary<string, object?> { ["traceId"] = context.TraceIdentifier });
}
