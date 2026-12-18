using GeoGateway.Api.Features.Administration.Membership.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace GeoGateway.Api.Features.Administration.Membership;

internal static class WorkspaceMembershipProblems
{
    internal static ValidationProblem Invalid(HttpContext context, string field, IReadOnlyList<string> failures) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = failures.ToArray() },
            title: "Invalid workspace access request", type: "urn:opengeoforge:problem:invalid-workspace-access",
            instance: context.Request.Path, extensions: new Dictionary<string, object?> { ["traceId"] = context.TraceIdentifier });

    internal static ForbidHttpResult Denied() => TypedResults.Forbid(authenticationSchemes: [JwtBearerDefaults.AuthenticationScheme]);

    internal static IResult Mutation(HttpContext context, WorkspaceAccessMutationStatus status) => status switch
    {
        WorkspaceAccessMutationStatus.Applied or WorkspaceAccessMutationStatus.Unchanged => TypedResults.NoContent(),
        WorkspaceAccessMutationStatus.Denied => Denied(),
        WorkspaceAccessMutationStatus.Missing => Problem(context, StatusCodes.Status404NotFound, "workspace-access-resource-not-found"),
        WorkspaceAccessMutationStatus.Paused => Problem(context, StatusCodes.Status409Conflict, "workspace-paused"),
        WorkspaceAccessMutationStatus.Conflict => Problem(context, StatusCodes.Status409Conflict, "workspace-membership-conflict"),
        _ => throw new InvalidOperationException("Unexpected workspace access outcome.")
    };

    internal static ProblemHttpResult Storage(HttpContext context, NpgsqlException? error = null) =>
        error?.InnerException is TimeoutException || error?.SqlState is PostgresErrorCodes.QueryCanceled or PostgresErrorCodes.LockNotAvailable
            ? Problem(context, StatusCodes.Status504GatewayTimeout, "workspace-access-timeout")
            : Problem(context, StatusCodes.Status503ServiceUnavailable, "workspace-access-unavailable");

    private static ProblemHttpResult Problem(HttpContext context, int status, string code) => TypedResults.Problem(new ProblemDetails
    {
        Status = status,
        Type = $"urn:opengeoforge:problem:{code}",
        Instance = context.Request.Path,
        Extensions = { ["traceId"] = context.TraceIdentifier }
    });
}
