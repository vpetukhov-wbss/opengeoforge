using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace GeoGateway.Api.Features.AccessControl.Http;

internal static class AccessProblems
{
    internal static ProblemHttpResult Create(HttpContext context, int status, string code) => TypedResults.Problem(new ProblemDetails
    {
        Status = status,
        Type = $"urn:opengeoforge:problem:{code}",
        Title = status switch
        {
            StatusCodes.Status401Unauthorized => "Authentication required",
            StatusCodes.Status403Forbidden => "Access denied",
            StatusCodes.Status429TooManyRequests => "Request budget exceeded",
            _ => "Request time budget exceeded"
        },
        Instance = context.Request.Path,
        Extensions = { ["traceId"] = context.TraceIdentifier }
    });
}
