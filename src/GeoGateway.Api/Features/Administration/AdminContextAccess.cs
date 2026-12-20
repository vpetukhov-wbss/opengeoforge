using System.Security.Claims;
using GeoGateway.Api.Features.AccessControl.Authorization.Rules;
using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Features.Administration.Membership;
using GeoGateway.Api.Features.Administration.Membership.Data;
using GeoGateway.Api.Features.Administration.Rules;
using GeoGateway.Api.Validation;
using OpenGeoForge.Contracts.Administration.Responses;

namespace GeoGateway.Api.Features.Administration;

internal static class AdminContextAccess
{
    private const string WorkspaceAdminClaim = "ogf_workspace_admin";
    private static readonly ValidatingRule<Claim[]> WorkspaceGrants = new(new WorkspaceAdminGrantRule());

    internal static async Task<AdminContextResponse?> ResolveAsync(HttpContext context, AccessControlOptions settings,
        WorkspaceMembershipStore membership, CancellationToken cancellationToken)
    {
        var caller = context.User;
        if (!PlatformAdminAccess.BelongsToDeployment(caller, settings))
        {
            return null;
        }

        var canReadPlatform = PlatformAdminAccess.HasScope(caller, PlatformAdminAccess.ReadScope);
        var canWritePlatform = PlatformAdminAccess.HasScope(caller, PlatformAdminAccess.WriteScope);
        var canDelegatePlatform = PlatformAdminAccess.HasScope(caller, PlatformAdminAccess.DelegateScope);
        var actor = WorkspaceMembershipAuthority.Resolve(caller, settings, context.TraceIdentifier);
        var workspaceNames = actor is null
            ? new Dictionary<string, string>()
            : await membership.ReadWorkspacesAsync(actor, cancellationToken);
        var workspaceIds = membership.Enabled ? workspaceNames.Keys.ToArray() : ReadReferenceProfileClaims(caller);

        if (workspaceIds is null || (!canReadPlatform && !canWritePlatform && !canDelegatePlatform && workspaceIds.Count == 0))
        {
            return null;
        }

        return new AdminContextResponse
        {
            CanReadPlatform = canReadPlatform,
            CanWritePlatform = canWritePlatform,
            CanDelegatePlatform = canDelegatePlatform,
            WorkspaceIds = workspaceIds,
            WorkspaceNames = workspaceNames,
            CanWriteWorkspace = workspaceNames.Count > 0 && actor?.CanWriteWorkspace == true,
            PlatformGrantScopes = actor?.CanDelegatePlatform == true ? WorkspaceMembershipStore.ToPermissions(actor.OperationMask) : null
        };
    }

    private static IReadOnlyList<string>? ReadReferenceProfileClaims(ClaimsPrincipal caller)
    {
        if (!RequiredScopeRule.HasScope(caller, WorkspaceMembershipAuthority.ReadScope))
        {
            return [];
        }
        var claims = caller.Claims.Where(static claim => claim.Type == WorkspaceAdminClaim)
            .Take(WorkspaceAdminGrantRule.MaximumGrants + 1).ToArray();
        return WorkspaceGrants.Validate(claims).Count == 0
            ? claims.Select(static claim => claim.Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray()
            : null;
    }
}
