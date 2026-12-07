using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace GeoGateway.Api.Features.Catalog.Errors;

internal static class CatalogProblems
{
    internal static ValidationProblem InvalidRequest(HttpContext context, string field, IReadOnlyList<string> failures) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = failures.ToArray() },
            type: "urn:opengeoforge:problem:invalid-request", title: "Invalid catalogue request",
            instance: context.Request.Path,
            extensions: new Dictionary<string, object?> { ["traceId"] = context.TraceIdentifier });

    internal static ProblemHttpResult LayerNotFound(HttpContext context) => TypedResults.Problem(new ProblemDetails
    {
        Status = StatusCodes.Status404NotFound,
        Type = "urn:opengeoforge:problem:layer-not-found",
        Title = "Layer not found",
        Detail = "The requested layer is not available.",
        Instance = context.Request.Path,
        Extensions = { ["traceId"] = context.TraceIdentifier }
    });
}
