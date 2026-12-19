using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Features.AccessControl.Limits;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using OpenGeoForge.Contracts.Administration.Responses;

namespace GeoGateway.Api.Features.Administration;

internal static class AdministrationEndpoints
{
    internal static void MapAdministrationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var bearerPolicy = new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme).RequireAuthenticatedUser().Build();
        endpoints.MapGet("/api/v1/admin/context", ReadContext)
            .WithGroupName("v1").WithTags("Administration").WithName("GetAdminContext")
            .WithSummary("Read the caller's administrative access context")
            .WithDescription("Returns the platform read capability and explicit workspace IDs granted by the caller's signed access token. Requires a secured deployment. The response is served with no-store.")
            .RequireAuthorization(bearerPolicy).WithRequestTimeout(ConfigureAccessLimits.TimeoutPolicy)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests).ProducesProblem(StatusCodes.Status504GatewayTimeout)
            .ProducesProblem(StatusCodes.Status500InternalServerError)
            .AddOpenApiOperationTransformer((operation, context, _) =>
            {
                operation.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(JwtBearerDefaults.AuthenticationScheme, context.Document)] = [] }];
                return Task.CompletedTask;
            });
    }

    private static Results<Ok<AdminContextResponse>, ForbidHttpResult> ReadContext(HttpContext context, IOptions<AccessControlOptions> access)
    {
        var administrativeAccess = AdminContextAccess.Resolve(context.User, access.Value);
        return administrativeAccess is not null
            ? TypedResults.Ok(administrativeAccess)
            : TypedResults.Forbid(authenticationSchemes: [JwtBearerDefaults.AuthenticationScheme]);
    }
}
