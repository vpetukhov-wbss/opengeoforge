using System.Security.Claims;
using GeoGateway.Api.Features.AccessControl.Authorization;
using GeoGateway.Api.Features.AccessControl.Authorization.Rules;
using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Features.Administration.Audit.Rules;
using GeoGateway.Api.Features.Administration.Membership.Data;
using Microsoft.Extensions.Options;

namespace GeoGateway.Api.Features.Administration.Membership;

internal static class WorkspaceMembershipAuthority
{
    internal const string ReadScope = "ogf.admin.workspace.read";
    internal const string WriteScope = "ogf.admin.workspace.write";
    private static readonly LayerOperation[] Operations = Enum.GetValues<LayerOperation>();

    internal static WorkspaceMembershipActor? Resolve(HttpContext context) => Resolve(context.User,
        context.RequestServices.GetRequiredService<IOptions<AccessControlOptions>>().Value, context.TraceIdentifier);

    internal static WorkspaceMembershipActor? Resolve(ClaimsPrincipal caller, AccessControlOptions settings, string correlationId)
    {
        if (caller.Identity?.IsAuthenticated != true || !PlatformAdminAccess.BelongsToDeployment(caller, settings))
        {
            return null;
        }

        var issuer = caller.FindFirstValue("iss");
        var subject = caller.FindFirstValue("sub");
        if (!AdminAuditActorRule.IsValid(issuer, subject))
        {
            return null;
        }

        var permittedOperations = 0;
        foreach (var operation in Operations)
        {
            if (RequiredScopeRule.HasScope(caller, RequiredScopeRule.ScopeFor(operation)))
            {
                permittedOperations |= 1 << (int)operation;
            }
        }

        return new WorkspaceMembershipActor
        {
            Issuer = issuer!,
            Subject = subject!,
            CorrelationId = correlationId,
            CanReadPlatform = PlatformAdminAccess.HasScope(caller, PlatformAdminAccess.ReadScope),
            CanWritePlatform = PlatformAdminAccess.HasScope(caller, PlatformAdminAccess.WriteScope),
            CanDelegatePlatform = PlatformAdminAccess.HasScope(caller, PlatformAdminAccess.DelegateScope),
            CanReadWorkspace = RequiredScopeRule.HasScope(caller, ReadScope),
            CanWriteWorkspace = RequiredScopeRule.HasScope(caller, WriteScope),
            OperationMask = permittedOperations
        };
    }
}
