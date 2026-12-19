using GeoGateway.Api.Features.AccessControl.Authorization.Rules;
using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Features.Administration.Membership;
using GeoGateway.Api.Features.Administration.Membership.Data;
using GeoGateway.Api.Features.Catalog;
using GeoGateway.Api.Features.Catalog.Rules;
using GeoGateway.Api.Validation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Npgsql;

namespace GeoGateway.Api.Features.AccessControl.Authorization;

internal sealed class LayerAccessHandler(IOptions<AccessControlOptions> options, PublishedLayerCatalog catalog,
    WorkspaceMembershipStore membership)
    : AuthorizationHandler<LayerAccessRequirement>
{
    private static readonly ValidatingRule<LayerAuthorizationInput> Validation = new(
        new AuthenticatedCallerRule(), new DeploymentTenantRule(), new RequiredScopeRule(), new LayerGrantRule());
    private static readonly ValidatingRule<string> LayerIds = new(new LayerIdLengthRule(), new LayerIdFormatRule());
    private readonly ValidatingRule<LayerAuthorizationInput> publicReferenceValidation = new(new PublicReferenceAccessRule(catalog));

    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, LayerAccessRequirement requirement)
    {
        var resource = context.Resource as LayerAccessRequest;
        if (context.Resource is HttpContext http)
        {
            if (http.GetEndpoint() is not RouteEndpoint)
            {
                context.Succeed(requirement); // Unmapped/framework rejection endpoints retain 404/405; no application route handler can run.
                return;
            }
            if (http.GetEndpoint()?.Metadata.GetMetadata<LayerAccessMetadata>() is { } metadata)
            {
                resource = new()
                {
                    Operation = metadata.Operation,
                    LayerId = ReadLayer(http, metadata),
                    WorkspaceOnly = metadata.WorkspaceOnly,
                    CancellationToken = http.RequestAborted
                };
            }
        }
        if (resource is null)
        {
            return; // Fail closed on a mapped route with missing resource metadata.
        }
        var input = new LayerAuthorizationInput { Principal = context.User, Resource = resource, Configuration = options.Value };
        if (resource.WorkspaceOnly || (membership.Enabled && input.Configuration.Enabled && resource.LayerId is { } id &&
                                       !ReferenceLayerIds.All.Contains(id, StringComparer.Ordinal)))
        {
            if (await ResolveWorkspaceLayerAsync(input, context.Resource as HttpContext) is { } access)
            {
                if (context.Resource is HttpContext request)
                {
                    request.Items[(typeof(WorkspaceLayerAccess), resource.LayerId)] = access;
                }
                context.Succeed(requirement);
            }
            return;
        }

        var validation = input.Configuration.Enabled ? Validation : publicReferenceValidation;
        if (validation.Validate(input).Count == 0)
        {
            context.Succeed(requirement);
        }
    }

    private async Task<WorkspaceLayerAccess?> ResolveWorkspaceLayerAsync(LayerAuthorizationInput input, HttpContext? context)
    {
        var resource = input.Resource;
        if (!membership.Enabled || resource.LayerId is not string layerId ||
            LayerIds.Validate(layerId).Count != 0 ||
            !RequiredScopeRule.HasScope(input.Principal, RequiredScopeRule.ScopeFor(resource.Operation)) ||
            WorkspaceMembershipAuthority.Resolve(input.Principal, input.Configuration, context?.TraceIdentifier ?? "layer-access") is not { } actor)
        {
            return null;
        }
        try
        {
            var access = await membership.GetLayerAccessAsync(layerId, actor, resource.CancellationToken);
            return access is { } candidate && (candidate.OperationMask & (1 << (int)resource.Operation)) != 0 ? candidate : null;
        }
        catch (NpgsqlException) when (!resource.CancellationToken.IsCancellationRequested)
        {
            return null; // A missing grant and unavailable authorization data both fail closed.
        }
    }

    private static string? ReadLayer(HttpContext context, LayerAccessMetadata metadata)
    {
        if (metadata.LayerQueryParameter is not { } parameter) return context.Request.RouteValues["layerId"]?.ToString();
        return context.Request.Query.TryGetValue(parameter, out var values) && values.Count == 1 ? values[0] : null;
    }
}
