using GeoGateway.Api.Features.AccessControl;
using GeoGateway.Api.Features.AccessControl.Authorization;
using GeoGateway.Api.Features.Administration.Membership.Data;
using OpenGeoForge.Contracts.Administration.Membership.Responses;

namespace GeoGateway.Api.Features.Administration.Membership;

internal static class EffectiveWorkspaceLayerPermissionsEndpoint
{
    internal static void MapEffectiveWorkspaceLayerPermissions(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/v1/workspace-layers/{layerId}/permissions", Read)
            .WithGroupName("v1").WithTags("Workspace layer access").WithName("GetEffectiveWorkspaceLayerPermissions")
            .WithSummary("Read the caller's effective permissions on a workspace layer")
            .WithDescription("Requires the exact discover grant and scope. Permissions combine current membership, workspace state, exact layer grants and signed operation scopes. No-store.")
            .WithLayerAccess(LayerOperation.Discover, workspaceOnly: true).DescribeAdministrativeAccess()
            .Produces<EffectiveWorkspaceLayerPermissions>();

    private static IResult Read(string layerId, HttpContext context)
    {
        if (!context.Items.TryGetValue((typeof(WorkspaceLayerAccess), layerId), out var value) || value is not WorkspaceLayerAccess access)
        {
            return WorkspaceMembershipProblems.Denied();
        }

        return TypedResults.Ok(new EffectiveWorkspaceLayerPermissions
        {
            WorkspaceId = access.WorkspaceId,
            Permissions = WorkspaceMembershipStore.ToPermissions(access.OperationMask)
        });
    }
}
