using System.Security.Claims;

namespace GeoGateway.Api.Features.Administration.Workspaces.Data;

internal readonly record struct WorkspaceActor(string Issuer, string Subject, string CorrelationId)
{
    internal static WorkspaceActor From(HttpContext context) => new(
        Issuer: context.User.FindFirstValue("iss")!,
        Subject: context.User.FindFirstValue("sub")!,
        CorrelationId: context.TraceIdentifier);
}
