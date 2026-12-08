using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace GeoGateway.Api.Features.Wms.Errors;

internal static class WmsProblems
{
    internal static ValidationProblem Invalid(HttpContext context, IReadOnlyList<string> failures) => TypedResults.ValidationProblem(
        new Dictionary<string, string[]> { ["query"] = failures.ToArray() },
        title: "Invalid WMS request", type: "urn:opengeoforge:problem:invalid-wms-request", instance: context.Request.Path,
        extensions: new Dictionary<string, object?> { ["traceId"] = context.TraceIdentifier });

    internal static ProblemHttpResult Unavailable(HttpContext context) => Failure(context, StatusCodes.Status503ServiceUnavailable, "wms-unavailable");
    internal static ProblemHttpResult Upstream(HttpContext context) => Failure(context, StatusCodes.Status502BadGateway, "wms-upstream-failure");
    internal static ProblemHttpResult Timeout(HttpContext context) => Failure(context, StatusCodes.Status504GatewayTimeout, "wms-timeout");

    private static ProblemHttpResult Failure(HttpContext context, int status, string code) => TypedResults.Problem(new ProblemDetails
    {
        Status = status,
        Type = "urn:opengeoforge:problem:" + code,
        Title = status switch { 503 => "Map rendering unavailable", 504 => "Map rendering time budget exceeded", _ => "Map renderer failed" },
        Instance = context.Request.Path,
        Extensions = { ["traceId"] = context.TraceIdentifier }
    });
}
