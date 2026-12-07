using GeoGateway.Api.Features.AccessControl.Authorization.Rules;
using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Features.Catalog;
using GeoGateway.Api.Validation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace GeoGateway.Api.Features.AccessControl.Authorization;

internal sealed class LayerAccessHandler(IOptions<AccessControlOptions> options, PublishedLayerCatalog catalog)
    : AuthorizationHandler<LayerAccessRequirement>
{
    private static readonly ValidatingRule<LayerAuthorizationInput> Validation = new(
        new AuthenticatedCallerRule(), new DeploymentTenantRule(), new RequiredScopeRule(), new LayerGrantRule());
    private readonly ValidatingRule<LayerAuthorizationInput> publicReferenceValidation = new(new PublicReferenceAccessRule(catalog));

    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, LayerAccessRequirement requirement)
    {
        var resource = context.Resource as LayerAccessRequest;
        if (context.Resource is HttpContext http)
        {
            if (http.GetEndpoint() is not RouteEndpoint)
            {
                context.Succeed(requirement); // Unmapped/framework rejection endpoints retain 404/405; no application route handler can run.
                return Task.CompletedTask;
            }
            if (http.GetEndpoint()?.Metadata.GetMetadata<LayerAccessMetadata>() is { } metadata)
            {
                resource = new() { Operation = metadata.Operation, LayerId = ReadLayer(http, metadata) };
            }
        }
        if (resource is null)
        {
            return Task.CompletedTask; // Fail closed on a mapped route with missing resource metadata.
        }
        var input = new LayerAuthorizationInput { Principal = context.User, Resource = resource, Configuration = options.Value };
        var validation = input.Configuration.Enabled ? Validation : publicReferenceValidation;
        if (validation.Validate(input).Count == 0)
        {
            context.Succeed(requirement);
        }
        return Task.CompletedTask;
    }

    private static string? ReadLayer(HttpContext context, LayerAccessMetadata metadata)
    {
        if (metadata.LayerQueryParameter is not { } parameter) return context.Request.RouteValues["layerId"]?.ToString();
        return context.Request.Query.TryGetValue(parameter, out var values) && values.Count == 1 ? values[0] : null;
    }
}
