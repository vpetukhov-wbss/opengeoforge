using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Features.AccessControl.Limits;
using GeoGateway.Api.Features.Administration.Workspaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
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
    }

    internal static void MapAdministrationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var bearerPolicy = new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme).RequireAuthenticatedUser().Build();
        var group = endpoints.MapGroup("/api/v1/admin").WithGroupName("v1").WithTags("Administration");
        group.MapGet("/context", ReadContext)
            .WithName("GetAdminContext")
            .WithSummary("Read the caller's administrative access context")
            .WithDescription("Returns separate platform read and write capabilities and explicit workspace IDs from the caller's signed access token. Requires a secured deployment. No-store.")
            .RequireAuthorization(bearerPolicy).DescribeAdministrativeAccess();
        group.MapWorkspaceDirectory();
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

    private static Results<Ok<AdminContextResponse>, ForbidHttpResult> ReadContext(HttpContext context, IOptions<AccessControlOptions> access)
    {
        var administrativeAccess = AdminContextAccess.Resolve(context.User, access.Value);
        return administrativeAccess is not null
            ? TypedResults.Ok(administrativeAccess)
            : TypedResults.Forbid(authenticationSchemes: [JwtBearerDefaults.AuthenticationScheme]);
    }
}
