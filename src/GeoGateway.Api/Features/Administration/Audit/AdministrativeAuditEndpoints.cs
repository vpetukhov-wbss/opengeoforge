using System.Globalization;
using GeoGateway.Api.Features.Administration.Audit.Rules;
using GeoGateway.Api.Features.Administration.Membership;
using GeoGateway.Api.Validation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Npgsql;
using OpenGeoForge.Contracts.Administration.Audit.Models;
using OpenGeoForge.Contracts.Administration.Audit.Responses;

namespace GeoGateway.Api.Features.Administration.Audit;

internal static class AdministrativeAuditEndpoints
{
    private const string WorkspaceReadPolicy = "WorkspaceAuditRead";
    private static readonly ValidatingRule<AdministrativeAuditQuery> QueryValidation = new(new AdministrativeAuditQueryRule());

    internal static void AddAdministrativeAudit(this IServiceCollection services)
    {
        services.AddSingleton<AdministrativeAuditReader>();
        services.AddAuthorizationBuilder().AddPolicy(WorkspaceReadPolicy, policy => policy
            .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme).RequireAuthenticatedUser()
            .RequireAssertion(context => context.Resource is HttpContext http &&
                WorkspaceMembershipAuthority.Resolve(http)?.CanReadWorkspace == true));
    }

    internal static void MapAdministrativeAudit(this RouteGroupBuilder group)
    {
        group.MapGet("/audit", ReadPlatformAsync)
            .WithName("ListPlatformAudit").WithSummary("Read the administrative audit across the installation")
            .WithDescription("Platform read scope required. Decimal event cursors are exclusive. No-store.")
            .RequireAuthorization(PlatformAdminAccess.ReadScope).DescribeAudit();
        group.MapGet("/workspaces/{workspaceId}/audit", ReadWorkspaceAsync)
            .WithName("ListWorkspaceAudit").WithSummary("Read the audit for one active workspace")
            .WithDescription("Requires live workspace administrator assignment and workspace read scope. No-store.")
            .RequireAuthorization(WorkspaceReadPolicy).DescribeAudit();
    }

    private static void DescribeAudit(this RouteHandlerBuilder endpoint) => endpoint.DescribeAdministrativeAccess()
        .Produces<AdministrativeAuditResponse>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    private static Task<IResult> ReadPlatformAsync([AsParameters] AdministrativeAuditQuery query, HttpContext context,
        AdministrativeAuditReader reader, CancellationToken cancellation) => ExecuteAsync(query, context, reader,
        async page => await reader.ReadPlatformAsync(page, cancellation));

    private static Task<IResult> ReadWorkspaceAsync(Guid workspaceId, [AsParameters] AdministrativeAuditQuery query,
        HttpContext context, AdministrativeAuditReader reader, CancellationToken cancellation) => WorkspaceMembershipAuthority.Resolve(context) is { } actor
        ? ExecuteAsync(query, context, reader, page => reader.ReadWorkspaceAsync(workspaceId, actor, page, cancellation))
        : Task.FromResult<IResult>(WorkspaceMembershipProblems.Denied());

    private static async Task<IResult> ExecuteAsync(AdministrativeAuditQuery query, HttpContext context,
        AdministrativeAuditReader reader, Func<AdminAuditPageRequest, Task<AdminAuditPage?>> read)
    {
        context.Response.Headers.CacheControl = "no-store";
        var failures = QueryValidation.Validate(query);
        if (failures.Count != 0)
        {
            return WorkspaceMembershipProblems.Invalid(context, "page", failures);
        }
        if (!reader.Enabled)
        {
            return WorkspaceMembershipProblems.Storage(context);
        }
        var request = new AdminAuditPageRequest(query.Limit ?? 50,
            query.Before is null ? null : long.Parse(query.Before, CultureInfo.InvariantCulture));
        try
        {
            var page = await read(request);
            return page is null ? WorkspaceMembershipProblems.Denied() : TypedResults.Ok(ToResponse(page));
        }
        catch (NpgsqlException error) when (!context.RequestAborted.IsCancellationRequested)
        {
            return WorkspaceMembershipProblems.Storage(context, error);
        }
    }

    private static AdministrativeAuditResponse ToResponse(AdminAuditPage page) => new()
    {
        Entries = page.Entries.Select(entry => new AdministrativeAuditEntry
        {
            EventId = entry.EventId.ToString(CultureInfo.InvariantCulture),
            RecordedAt = entry.RecordedAt,
            ActorIssuer = entry.Event.ActorIssuer,
            ActorSubject = entry.Event.ActorSubject,
            ActionCode = entry.Event.ActionCode,
            ResourceId = entry.Event.ResourceId,
            WorkspaceId = entry.Event.WorkspaceId,
            Outcome = entry.Event.Outcome.ToString().ToLowerInvariant(),
            CorrelationId = entry.Event.CorrelationId
        }).ToArray(),
        NextBefore = page.NextBeforeEventId?.ToString(CultureInfo.InvariantCulture)
    };
}
