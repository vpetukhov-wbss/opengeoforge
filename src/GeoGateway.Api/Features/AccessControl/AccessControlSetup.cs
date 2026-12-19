using GeoGateway.Api.Features.AccessControl.Authentication;
using GeoGateway.Api.Features.AccessControl.Authorization;
using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Features.AccessControl.Configuration.Rules;
using GeoGateway.Api.Features.AccessControl.Limits;
using GeoGateway.Api.Features.AccessControl.OpenApi;
using GeoGateway.Api.Validation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace GeoGateway.Api.Features.AccessControl;

internal static class AccessControlSetup
{
    internal static void AddAccessControl(this IServiceCollection services)
    {
        services.AddSingleton<IValidationRule<AccessControlOptions>, IdentityConfigurationRule>();
        services.AddSingleton<IValidationRule<AccessControlOptions>, DeploymentTenantConfigurationRule>();
        services.AddSingleton<IValidationRule<AccessControlOptions>, PublicSigningKeysRule>();
        services.AddSingleton<IValidationRule<AccessControlOptions>, AllowedOriginsRule>();
        services.AddSingleton<IValidateOptions<AccessControlOptions>, RuleOptionsValidator<AccessControlOptions>>();
        services.AddOptions<AccessControlOptions>().BindConfiguration(AccessControlOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidationRule<AccessLimitsOptions>, AccessLimitsRule>();
        services.AddSingleton<IValidateOptions<AccessLimitsOptions>, RuleOptionsValidator<AccessLimitsOptions>>();
        services.AddOptions<AccessLimitsOptions>().BindConfiguration(AccessLimitsOptions.SectionName).ValidateOnStart();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).ValidateOnStart();
        services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfigureBearerOptions>();
        services.AddSingleton<IAuthorizationHandler, LayerAccessHandler>();
        services.AddScoped<LayerAccess>();
        services.AddAuthorization(options =>
        {
            var policy = new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme).AddRequirements(new LayerAccessRequirement()).Build();
            options.AddPolicy(LayerAccess.PolicyName, policy);
            options.FallbackPolicy = policy; // A mapped application route without operation metadata fails closed.
        });
        services.AddCors();
        services.AddSingleton<IConfigureOptions<CorsOptions>, ConfigureAccessCors>();
        services.AddRateLimiter();
        services.AddRequestTimeouts();
        services.AddSingleton<IConfigureOptions<RateLimiterOptions>, ConfigureAccessLimits>();
        services.AddSingleton<IConfigureOptions<RequestTimeoutOptions>, ConfigureAccessLimits>();
        services.AddOpenApi("v1", options => options.AddDocumentTransformer<AccessControlDocumentTransformer>());
    }

    internal static void UseAccessControl(this WebApplication app)
    {
        app.UseRouting();
        app.UseCors(ConfigureAccessCors.PolicyName);
        app.UseRequestTimeouts();
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseAuthorization();
    }

    internal static RouteHandlerBuilder WithLayerAccess(this RouteHandlerBuilder endpoint, LayerOperation operation,
        bool workspaceOnly = false, string? layerQueryParameter = null)
    {
        endpoint.WithMetadata(new LayerAccessMetadata(operation, workspaceOnly) { LayerQueryParameter = layerQueryParameter })
            .RequireAuthorization(LayerAccess.PolicyName)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests).ProducesProblem(StatusCodes.Status504GatewayTimeout);
        endpoint.WithRequestTimeout(ConfigureAccessLimits.TimeoutPolicy);
        return endpoint;
    }
}
