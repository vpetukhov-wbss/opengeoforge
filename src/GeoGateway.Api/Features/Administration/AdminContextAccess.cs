using System.Security.Claims;
using GeoGateway.Api.Features.AccessControl.Authorization.Rules;
using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Features.Administration.Rules;
using GeoGateway.Api.Validation;
using OpenGeoForge.Contracts.Administration.Responses;

namespace GeoGateway.Api.Features.Administration;

internal static class AdminContextAccess
{
    private const string WorkspaceReadScope = "ogf.admin.workspace.read";
    private const string WorkspaceAdminClaim = "ogf_workspace_admin";
    private static readonly ValidatingRule<Claim[]> WorkspaceGrants = new(new WorkspaceAdminGrantRule());

    internal static AdminContextResponse? Resolve(ClaimsPrincipal caller, AccessControlOptions settings)
    {
        if (!PlatformAdminAccess.BelongsToDeployment(caller, settings))
        {
            return null;
        }

        var canReadPlatform = PlatformAdminAccess.HasScope(caller, PlatformAdminAccess.ReadScope);
        var canWritePlatform = PlatformAdminAccess.HasScope(caller, PlatformAdminAccess.WriteScope);
        var workspaceGrants = RequiredScopeRule.HasScope(caller, WorkspaceReadScope)
            ? caller.Claims.Where(static claim => claim.Type == WorkspaceAdminClaim).Take(WorkspaceAdminGrantRule.MaximumGrants + 1).ToArray()
            : [];
        if ((!canReadPlatform && !canWritePlatform && workspaceGrants.Length == 0) || WorkspaceGrants.Validate(workspaceGrants).Count != 0)
        {
            return null;
        }

        return new AdminContextResponse
        {
            CanReadPlatform = canReadPlatform,
            CanWritePlatform = canWritePlatform,
            WorkspaceIds = workspaceGrants.Select(static claim => claim.Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray()
        };
    }
}
