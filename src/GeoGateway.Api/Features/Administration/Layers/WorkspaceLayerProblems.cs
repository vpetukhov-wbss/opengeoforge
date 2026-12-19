using GeoGateway.Api.Features.Administration.Layers.Data;
using GeoGateway.Api.Features.Administration.Membership;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace GeoGateway.Api.Features.Administration.Layers;

internal static class WorkspaceLayerProblems
{
    internal static ValidationProblem Invalid(HttpContext context, string field, IReadOnlyList<string> failures) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = failures.ToArray() },
            title: "Invalid workspace layer request", type: "urn:opengeoforge:problem:invalid-workspace-layer",
            instance: context.Request.Path, extensions: new Dictionary<string, object?> { ["traceId"] = context.TraceIdentifier });

    internal static IResult Mutation(HttpContext context, WorkspaceLayerMutationStatus status) => status switch
    {
        WorkspaceLayerMutationStatus.Denied => WorkspaceMembershipProblems.Denied(),
        WorkspaceLayerMutationStatus.Missing => Problem(context, StatusCodes.Status404NotFound, "workspace-layer-not-found"),
        WorkspaceLayerMutationStatus.Paused => Problem(context, StatusCodes.Status409Conflict, "workspace-paused"),
        WorkspaceLayerMutationStatus.VersionConflict => Problem(context, StatusCodes.Status409Conflict, "workspace-layer-version-conflict"),
        WorkspaceLayerMutationStatus.StateConflict => Problem(context, StatusCodes.Status409Conflict, "workspace-layer-state-conflict"),
        WorkspaceLayerMutationStatus.Duplicate => Problem(context, StatusCodes.Status409Conflict, "workspace-layer-id-conflict"),
        _ => throw new InvalidOperationException("The successful mutation has no layer response.")
    };

    internal static ProblemHttpResult Storage(HttpContext context, NpgsqlException? error = null) =>
        error?.InnerException is TimeoutException || error?.SqlState is PostgresErrorCodes.QueryCanceled or PostgresErrorCodes.LockNotAvailable
            ? Problem(context, StatusCodes.Status504GatewayTimeout, "workspace-layer-timeout")
            : Problem(context, StatusCodes.Status503ServiceUnavailable, "workspace-layer-catalog-unavailable");

    private static ProblemHttpResult Problem(HttpContext context, int status, string code) => TypedResults.Problem(new ProblemDetails
    {
        Status = status,
        Type = $"urn:opengeoforge:problem:{code}",
        Instance = context.Request.Path,
        Extensions = { ["traceId"] = context.TraceIdentifier }
    });
}
