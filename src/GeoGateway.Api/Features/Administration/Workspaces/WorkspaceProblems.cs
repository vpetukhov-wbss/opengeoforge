using GeoGateway.Api.Features.Administration.Workspaces.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace GeoGateway.Api.Features.Administration.Workspaces;

internal static class WorkspaceProblems
{
    internal static ValidationProblem Invalid(HttpContext context, string field, IReadOnlyList<string> failures) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = failures.ToArray() },
            title: "Invalid workspace request", type: "urn:opengeoforge:problem:invalid-workspace-request",
            instance: context.Request.Path, extensions: new Dictionary<string, object?> { ["traceId"] = context.TraceIdentifier });

    internal static ProblemHttpResult FromMutation(HttpContext context, WorkspaceMutationStatus status) => status switch
    {
        WorkspaceMutationStatus.NotFound => NotFound(context),
        WorkspaceMutationStatus.VersionConflict => Conflict(context, "workspace-version-conflict", "The workspace version has changed"),
        WorkspaceMutationStatus.StateConflict => Conflict(context, "workspace-state-conflict", "The workspace is already in the requested state"),
        WorkspaceMutationStatus.SlugConflict => Conflict(context, "workspace-slug-conflict", "The workspace slug is already in use"),
        _ => throw new InvalidOperationException("The successful mutation has no workspace response.")
    };

    internal static ProblemHttpResult NotFound(HttpContext context) => Problem(context, new ProblemDetails
    {
        Status = StatusCodes.Status404NotFound,
        Type = "urn:opengeoforge:problem:workspace-not-found",
        Title = "Workspace not found"
    });

    internal static ProblemHttpResult Unavailable(HttpContext context) => Problem(context, new ProblemDetails
    {
        Status = StatusCodes.Status503ServiceUnavailable,
        Type = "urn:opengeoforge:problem:workspace-directory-unavailable",
        Title = "The workspace directory is unavailable"
    });

    internal static ProblemHttpResult Timeout(HttpContext context) => Problem(context, new ProblemDetails
    {
        Status = StatusCodes.Status504GatewayTimeout,
        Type = "urn:opengeoforge:problem:workspace-directory-timeout",
        Title = "Workspace storage time budget exceeded"
    });

    private static ProblemHttpResult Conflict(HttpContext context, string code, string title) => Problem(context, new ProblemDetails
    {
        Status = StatusCodes.Status409Conflict,
        Type = $"urn:opengeoforge:problem:{code}",
        Title = title
    });

    private static ProblemHttpResult Problem(HttpContext context, ProblemDetails problem)
    {
        problem.Instance = context.Request.Path;
        problem.Extensions["traceId"] = context.TraceIdentifier;
        return TypedResults.Problem(problem);
    }
}
