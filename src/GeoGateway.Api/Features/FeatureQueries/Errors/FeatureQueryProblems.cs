using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace GeoGateway.Api.Features.FeatureQueries.Errors;

internal static class FeatureQueryProblems
{
    internal static ValidationProblem Invalid(HttpContext context, IReadOnlyList<string> failures) => TypedResults.ValidationProblem(
        new Dictionary<string, string[]> { ["query"] = failures.ToArray() },
        title: "Invalid feature query", type: "urn:opengeoforge:problem:invalid-feature-query",
        instance: context.Request.Path, extensions: new Dictionary<string, object?> { ["traceId"] = context.TraceIdentifier });

    internal static ProblemHttpResult NotFound(HttpContext context) => Problem(context, new ProblemDetails
    {
        Status = StatusCodes.Status404NotFound,
        Type = "urn:opengeoforge:problem:feature-not-found",
        Title = "Feature not found",
        Detail = "The requested feature is not available."
    });

    internal static ProblemHttpResult Unavailable(HttpContext context) => Problem(context, new ProblemDetails
    {
        Status = StatusCodes.Status503ServiceUnavailable,
        Type = "urn:opengeoforge:problem:feature-query-unavailable",
        Title = "Feature queries are unavailable"
    });

    internal static ProblemHttpResult Timeout(HttpContext context) => Problem(context, new ProblemDetails
    {
        Status = StatusCodes.Status504GatewayTimeout,
        Type = "urn:opengeoforge:problem:feature-query-timeout",
        Title = "Feature query time budget exceeded"
    });

    internal static ProblemHttpResult VertexLimit(HttpContext context, IReadOnlyList<string> failures) => Problem(context, new ProblemDetails
    {
        Status = StatusCodes.Status422UnprocessableEntity,
        Type = "urn:opengeoforge:problem:feature-vertex-limit",
        Title = "Feature page exceeds the vertex budget",
        Detail = failures[0]
    });

    private static ProblemHttpResult Problem(HttpContext context, ProblemDetails problem)
    {
        problem.Instance = context.Request.Path;
        problem.Extensions["traceId"] = context.TraceIdentifier;
        return TypedResults.Problem(problem);
    }
}
