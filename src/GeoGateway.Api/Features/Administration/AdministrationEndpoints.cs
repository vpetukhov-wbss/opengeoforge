using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Features.AccessControl.Limits;
using GeoGateway.Api.Features.Administration.Audit;
using GeoGateway.Api.Features.Administration.Layers;
using GeoGateway.Api.Features.Administration.Membership;
using GeoGateway.Api.Features.Administration.Membership.Data;
using GeoGateway.Api.Features.Administration.Operations;
using GeoGateway.Api.Features.Administration.Workspaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Npgsql;
using OpenGeoForge.Contracts.Administration.Responses;

namespace GeoGateway.Api.Features.Administration;

internal static class AdministrationEndpoints
{
    internal static void AddAdministration(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            .AddPolicy(PlatformAdminAccess.ReadScope, policy => PlatformAdminAccess.Require(policy, PlatformAdminAccess.ReadScope))
            .AddPolicy(PlatformAdminAccess.WriteScope, policy => PlatformAdminAccess.Require(policy, PlatformAdminAccess.WriteScope));
        services.AddWorkspaceDirectory();
        services.AddWorkspaceMembership();
        services.AddWorkspaceLayers();
        services.AddAdministrativeAudit();
    }

    internal static void MapAdministrationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var bearerPolicy = new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme).RequireAuthenticatedUser().Build();
        var group = endpoints.MapGroup("/api/v1/admin").WithGroupName("v1").WithTags("Administration");
        group.MapGet("/context", ReadContext)
            .WithName("GetAdminContext")
            .WithSummary("Read the caller's administrative access context")
            .WithDescription("Returns platform read, write and delegation capabilities and active workspace assignments in a directory-enabled deployment. No-store.")
            .RequireAuthorization(bearerPolicy).DescribeAdministrativeAccess().ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        group.MapWorkspaceDirectory();
        group.MapWorkspaceMembership();
        group.MapWorkspaceLayers();
        group.MapAdministrativeAudit();
        group.MapPlatformOperations();
        endpoints.MapEffectiveWorkspaceLayerPermissions();
        endpoints.MapPublishedWorkspaceLayers();
    }

    internal static RouteHandlerBuilder DescribeAdministrativeAccess(this RouteHandlerBuilder endpoint)
    {
        endpoint
            .WithRequestTimeout(ConfigureAccessLimits.TimeoutPolicy)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests).ProducesProblem(StatusCodes.Status504GatewayTimeout)
            .ProducesProblem(StatusCodes.Status500InternalServerError)
            .AddOpenApiOperationTransformer((operation, context, _) =>
            {
                operation.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(JwtBearerDefaults.AuthenticationScheme, context.Document)] = [] }];
                return Task.CompletedTask;
            });
        return endpoint;
    }

    private static async Task<Results<Ok<AdminContextResponse>, ForbidHttpResult, ProblemHttpResult>> ReadContext(HttpContext context,
        IOptions<AccessControlOptions> access, WorkspaceMembershipStore membership, CancellationToken cancellationToken)
    {
        try
        {
            var administrativeAccess = await AdminContextAccess.ResolveAsync(context, access.Value, membership, cancellationToken);
            return administrativeAccess is not null ? TypedResults.Ok(administrativeAccess) : WorkspaceMembershipProblems.Denied();
        }
        catch (NpgsqlException error) when (!cancellationToken.IsCancellationRequested)
        {
            return WorkspaceMembershipProblems.Storage(context, error);
        }
    }
}
